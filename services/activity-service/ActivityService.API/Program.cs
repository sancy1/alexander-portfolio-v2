// File: ActivityService.API/Program.cs
// Purpose: Boot activity-service — ApiPilot + JWT(JWKS) + EF Core + Redis-optional
//          + Portfolio.Resilience + per-source outbox pollers.

using DotNetEnv;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Text;
using ApiPilot.AspNetCore.DependencyInjection;
using ApiPilot.AspNetCore.Middleware;
using ApiPilot.AspNetCore.OpenApi;
using ApiPilot.AspNetCore.Serialization;
using ApiPilot.Security.Cookies;
using ApiPilot.Security.Csrf;
using ApiPilot.Security.Origin;
using Portfolio.Resilience.Extensions;
using Portfolio.Resilience.HttpClient;
using ActivityService.Application.Common;
using ActivityService.Application.Interfaces;
using ActivityService.Application.Interfaces.Events;
using ActivityService.Application.Interfaces.Messaging;
using ActivityService.Application.Interfaces.Services;
using ActivityService.Infrastructure.BackgroundServices;
using ActivityService.Infrastructure.Caching;
using ActivityService.Infrastructure.Events;
using ActivityService.Infrastructure.Inbox;
using ActivityService.Infrastructure.Logging;
using ActivityService.Infrastructure.Persistence;
using ActivityService.Infrastructure.Security;
using ActivityService.Infrastructure.Services;
using StackExchange.Redis;

// 1. Load .env
var envCandidates = new[]
{
    Path.Combine(Directory.GetCurrentDirectory(), ".env"),
    Path.Combine(AppContext.BaseDirectory, ".env"),
};
foreach (var candidate in envCandidates)
{
    if (File.Exists(candidate))
    {
        Env.Load(candidate);
        break;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables();
builder.Services.AddControllers().AddApiPilotJson();
builder.Services.AddApiPilotCorrelation();
builder.Services.AddScoped<ICorrelationContext, ActivityService.API.Adapters.ApiPilotCorrelationContext>();
builder.Services.AddApiPilotExceptions();
builder.Services.AddApiPilotPagination();
builder.Services.AddDataProtection();
builder.Services.AddApiPilotCookies();
builder.Services.AddCors(options =>
{
    options.AddPolicy("ExternalApi", policy =>
    {
        var origins = (Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS") ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (origins.Length > 0)
        {
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
        }
    });
});
builder.Services.AddApiPilotOriginPolicy(options =>
{
    options.Enabled = true;
    var allowedOrigins = (Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS") ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    foreach (var origin in allowedOrigins)
    {
        options.AllowedOrigins.Add(origin);
    }
    options.AllowSameOrigin = true;
    options.AllowMissingOrigin = true;
    options.AllowRefererFallback = false;
    options.MatchMode = OriginMatchMode.Exact;
    options.RejectionCode = "CSRF_ORIGIN_REJECTED";
});
builder.Services.AddApiPilotFetchMetadata();
builder.Services.AddApiPilotOpenApi(o =>
{
    o.DocumentTitle = "Activity Service API";
});

var isDevelopment = builder.Environment.IsDevelopment();
if (!isDevelopment || string.Equals(Environment.GetEnvironmentVariable("APIPILOT_FORCE_CSRF"), "true", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddApiPilotCsrf();
}

// ---- JWT (same issuer/audience as auth-service) ----
var jwtKey = Environment.GetEnvironmentVariable("JWT_SECRET")
    ?? builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT_SECRET is not set. Check .env");
if (jwtKey.Length < 32)
{
    throw new InvalidOperationException("JWT_SECRET must be at least 32 characters.");
}
var jwtIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER") ?? builder.Configuration["Jwt:Issuer"] ?? "auth-service";
var jwtAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? builder.Configuration["Jwt:Audience"] ?? "portfolio-api";

// HS256 is OFF by default when JWKS is configured (F-05 pattern).
var jwksUrl = Environment.GetEnvironmentVariable("JWKS_URL") ?? builder.Configuration["Jwt:JwksUrl"];
var hs256Flag = Environment.GetEnvironmentVariable("JWT_ALLOW_HS256") ?? builder.Configuration["Jwt:AllowHs256"];
var allowHs256 = hs256Flag is not null
    ? string.Equals(hs256Flag, "true", StringComparison.OrdinalIgnoreCase)
    : string.IsNullOrWhiteSpace(jwksUrl);
var signingKeys = new List<Microsoft.IdentityModel.Tokens.SecurityKey>();
if (allowHs256)
{
    signingKeys.Add(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)));
}

// JWKS fetch — HTTPS only, no redirects. Reused for startup load and kid-refresh.
async Task<List<Microsoft.IdentityModel.Tokens.SecurityKey>> FetchJwksKeysAsync()
{
    var keys = new List<Microsoft.IdentityModel.Tokens.SecurityKey>();
    using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(10)
    };
    var jwksJson = await http.GetStringAsync(jwksUrl);
    using var doc = System.Text.Json.JsonDocument.Parse(jwksJson);
    foreach (var k in doc.RootElement.GetProperty("keys").EnumerateArray())
    {
        if (k.GetProperty("kty").GetString() != "RSA") continue;
        var n = Base64UrlEncoder.DecodeBytes(k.GetProperty("n").GetString()!);
        var e = Base64UrlEncoder.DecodeBytes(k.GetProperty("e").GetString()!);
        var rsa = RSA.Create();
        rsa.ImportParameters(new RSAParameters { Modulus = n, Exponent = e });
        keys.Insert(0, new RsaSecurityKey(rsa)
        {
            KeyId = k.TryGetProperty("kid", out var kid) ? kid.GetString() : null,
        });
    }
    return keys;
}

var jwksEnabled = !string.IsNullOrWhiteSpace(jwksUrl);
var lastJwksRefresh = DateTime.MinValue;
if (jwksEnabled)
{
    // F-04: JWKS must be HTTPS (loopback http allowed for local dev) and must
    // not follow redirects (prevents downgrade/MITM).
    var jwksIsLoopback = jwksUrl!.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase)
                      || jwksUrl.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase)
                      || jwksUrl.StartsWith("http://[::1]", StringComparison.OrdinalIgnoreCase);
    if (!jwksIsLoopback && !jwksUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException("JWKS_URL must use HTTPS (http allowed only for localhost).");
    }
    try
    {
        signingKeys.InsertRange(0, await FetchJwksKeysAsync());
        lastJwksRefresh = DateTime.UtcNow;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"JWKS fetch failed ({jwksUrl}): {ex.Message} — HS256 fallback only.");
    }
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKeys = signingKeys,
            ClockSkew = TimeSpan.Zero
        };

        // kid-based refresh: on signature failure (unknown kid after rotation),
        // refetch JWKS once (30s cooldown) so the NEXT request succeeds.
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = async ctx =>
            {
                if (!jwksEnabled
                    || ctx.Exception is not Microsoft.IdentityModel.Tokens.SecurityTokenInvalidSignatureException
                    || (DateTime.UtcNow - lastJwksRefresh) < TimeSpan.FromSeconds(30))
                {
                    return;
                }
                try
                {
                    var fresh = await FetchJwksKeysAsync();
                    if (fresh.Count > 0)
                    {
                        // Swap in a NEW list — never mutate the list being validated.
                        var updated = new List<Microsoft.IdentityModel.Tokens.SecurityKey>(fresh);
                        if (allowHs256) updated.Add(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)));
                        options.TokenValidationParameters.IssuerSigningKeys = updated;
                        lastJwksRefresh = DateTime.UtcNow;
                        Console.WriteLine($"JWKS refreshed ({fresh.Count} keys) after unknown-kid failure.");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"JWKS refresh failed: {ex.Message}");
                }
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Admin", policy => policy.RequireRole("Admin"));
    options.AddPolicy("User", policy => policy.RequireRole("User"));
    options.AddPolicy("UserOrAdmin", policy =>
        policy.AddRequirements(new ActivityService.API.Security.UserOrAdminRequirement()));
});

// Auth context, security event logging, authorization handlers, rate limiter
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuthContext, ActivityService.API.Security.AuthContextAccessor>();
builder.Services.AddSingleton<ISecurityEventLogger, ActivityService.API.Security.SecurityEventLogger>();
builder.Services.AddScoped<IAuthorizationHandler, ActivityService.API.Security.AdminOnlyHandler>();
builder.Services.AddScoped<IAuthorizationHandler, ActivityService.API.Security.UserOrAdminHandler>();
builder.Services.AddSingleton<IRateLimiter>(sp =>
{
    var redis = sp.GetService<IConnectionMultiplexer>();
    var logger = sp.GetRequiredService<ILogger<RedisRateLimiter>>();
    return new RedisRateLimiter(redis, logger);
});

// Portfolio.Resilience policies (outbound HTTP only)
var resilienceConfig = builder.Configuration;

var loggerFactory = LoggerFactory.Create(logging => logging.AddConsole());
var structuredLogSink = new StructuredLogSink(
    loggerFactory.CreateLogger<StructuredLogSink>());
var inMemoryMetricSink = new Portfolio.Resilience.Sinks.InMemoryMetricSink();
var structuredMetricSink = new StructuredMetricSink(inMemoryMetricSink);
var sensitiveDataScrubber = new SensitiveDataScrubber();

builder.Services.AddPortfolioResilience(b =>
{
    b.AddLogSink(structuredLogSink);
    b.AddMetricSink(structuredMetricSink);

    b.Options.DefaultPolicy.Logging.ScrubSensitiveData = true;
    foreach (var policy in b.Options.Policies.Values)
    {
        policy.Logging.ScrubSensitiveData = true;
    }

    b.AddPolicy("neon-database", p =>
    {
        var startupMaxRetries = int.TryParse(resilienceConfig["DB_STARTUP_MAX_RETRIES"], out var v1) ? v1 : 10;
        var startupBaseDelaySeconds = double.TryParse(resilienceConfig["DB_STARTUP_BASE_DELAY_S"], out var v2) ? v2 : 2.0;
        var connectionTimeoutSeconds = int.TryParse(resilienceConfig["DB_CONN_TIMEOUT_S"], out var v3) ? v3 : 15;

        p.Retry.MaxAttempts = startupMaxRetries;
        p.Retry.BaseDelayMs = (int)(startupBaseDelaySeconds * 1000);
        p.Circuit.FailureThreshold = 5;
        p.Circuit.OpenDurationSeconds = 30;
        p.Timeout.TimeoutMs = connectionTimeoutSeconds * 1000;
    });

    b.AddPolicy("source-outbox-api", p =>
    {
        p.Retry.MaxAttempts = 3;
        p.Retry.BaseDelayMs = 200;
        p.Circuit.FailureThreshold = 5;
        p.Circuit.OpenDurationSeconds = 30;
        p.Timeout.TimeoutMs = 10000;
    });
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 10L * 1024 * 1024);

// Database settings
var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? throw new InvalidOperationException("DATABASE_URL is not set. Check .env");

builder.Services.Configure<DatabaseSettings>(opts =>
{
    opts.ConnectionString              = databaseUrl;
    opts.MaxPoolSize                   = GetEnvInt("DB_MAX_POOL", 10);
    opts.MinPoolSize                   = GetEnvInt("DB_MIN_POOL", 2);
    opts.ConnectionIdleLifetimeSeconds = GetEnvInt("DB_CONN_IDLE_LIFETIME_S", 300);
    opts.ConnectionTimeoutSeconds      = GetEnvInt("DB_CONN_TIMEOUT_S", 15);
    opts.CommandTimeoutSeconds         = GetEnvInt("DB_COMMAND_TIMEOUT_S", 30);
    opts.StartupMaxRetries             = GetEnvInt("DB_STARTUP_MAX_RETRIES", 10);
    opts.StartupBaseDelaySeconds       = GetEnvDouble("DB_STARTUP_BASE_DELAY_S", 2.0);
    opts.StartupMaxDelaySeconds        = GetEnvDouble("DB_STARTUP_MAX_DELAY_S", 30.0);
    opts.EfMaxRetryCount               = GetEnvInt("DB_EF_MAX_RETRY", 5);
    opts.EfMaxRetryDelaySeconds        = GetEnvInt("DB_EF_MAX_RETRY_DELAY_S", 10);
});

// Resilience services
builder.Services.AddSingleton<IDatabaseConnectionManager, DatabaseConnectionManager>();
builder.Services.AddSingleton<IDatabaseStartupVerifier, DatabaseStartupVerifier>();

// Inbox + projector + query service
builder.Services.AddScoped<IInboxProcessor, InboxProcessor>();
builder.Services.AddScoped<IActivityProjector, ActivityProjector>();
builder.Services.AddScoped<IActivityQueryService, ActivityQueryService>();

// Named HttpClients for each source service's outbox endpoint.
void AddSourceClient(string name, string envVar, string fallback)
{
    var url = Environment.GetEnvironmentVariable(envVar) ?? fallback;
    builder.Services.AddHttpClient(name, client =>
    {
        client.BaseAddress = new Uri(url);
        client.Timeout = TimeSpan.FromSeconds(10);
    }).AddResilientHandler("source-outbox-api");
}

AddSourceClient("auth-service", "AUTH_SERVICE_URL", "http://localhost:5000");
AddSourceClient("blog-service", "BLOG_SERVICE_URL", "http://localhost:5290");
AddSourceClient("record-service", "RECORD_SERVICE_URL", "http://localhost:5295");
AddSourceClient("project-service", "PROJECT_SERVICE_URL", "http://localhost:5296");
AddSourceClient("ai-studio", "AI_STUDIO_URL", "http://localhost:8000");

// Per-source pollers — one BackgroundService each.
builder.Services.AddHostedService(sp => new SourceOutboxPollerJob(
    new SourceOutboxPollerJobOptions
    {
        SourceService = "auth-service",
        HttpClientName = "auth-service",
        ApiKeyEnvVar = "AUTH_SERVICE_API_KEY",
        OutboxPath = "/api/outbox",
    },
    sp.GetRequiredService<IServiceScopeFactory>(),
    sp.GetRequiredService<IHttpClientFactory>(),
    sp.GetRequiredService<IConfiguration>(),
    sp.GetRequiredService<ILogger<SourceOutboxPollerJob>>()));

builder.Services.AddHostedService(sp => new SourceOutboxPollerJob(
    new SourceOutboxPollerJobOptions
    {
        SourceService = "blog-service",
        HttpClientName = "blog-service",
        ApiKeyEnvVar = "BLOG_SERVICE_API_KEY",
        OutboxPath = "/api/v1/outbox",
    },
    sp.GetRequiredService<IServiceScopeFactory>(),
    sp.GetRequiredService<IHttpClientFactory>(),
    sp.GetRequiredService<IConfiguration>(),
    sp.GetRequiredService<ILogger<SourceOutboxPollerJob>>()));

builder.Services.AddHostedService(sp => new SourceOutboxPollerJob(
    new SourceOutboxPollerJobOptions
    {
        SourceService = "record-service",
        HttpClientName = "record-service",
        ApiKeyEnvVar = "RECORD_SERVICE_API_KEY",
        OutboxPath = "/api/v1/outbox",
    },
    sp.GetRequiredService<IServiceScopeFactory>(),
    sp.GetRequiredService<IHttpClientFactory>(),
    sp.GetRequiredService<IConfiguration>(),
    sp.GetRequiredService<ILogger<SourceOutboxPollerJob>>()));

builder.Services.AddHostedService(sp => new SourceOutboxPollerJob(
    new SourceOutboxPollerJobOptions
    {
        SourceService = "project-service",
        HttpClientName = "project-service",
        ApiKeyEnvVar = "PROJECT_SERVICE_API_KEY",
        OutboxPath = "/api/v1/outbox",
    },
    sp.GetRequiredService<IServiceScopeFactory>(),
    sp.GetRequiredService<IHttpClientFactory>(),
    sp.GetRequiredService<IConfiguration>(),
    sp.GetRequiredService<ILogger<SourceOutboxPollerJob>>()));

builder.Services.AddHostedService(sp => new ActivityRetentionJob(
    sp.GetRequiredService<IServiceScopeFactory>(),
    sp.GetRequiredService<ILogger<ActivityRetentionJob>>()));

builder.Services.AddHostedService(sp => new SourceOutboxPollerJob(
    new SourceOutboxPollerJobOptions
    {
        SourceService = "ai-studio",
        HttpClientName = "ai-studio",
        ApiKeyEnvVar = "AI_STUDIO_API_KEY",
        OutboxPath = "/api/v1/outbox",
    },
    sp.GetRequiredService<IServiceScopeFactory>(),
    sp.GetRequiredService<IHttpClientFactory>(),
    sp.GetRequiredService<IConfiguration>(),
    sp.GetRequiredService<ILogger<SourceOutboxPollerJob>>()));

// Redis (optional — rate limiter + cache fallback)
builder.Services.AddSingleton<IRedisConnectionManager, RedisConnectionManager>();
builder.Services.AddSingleton<IRedisStartupVerifier, RedisStartupVerifier>();

var redisHost = Environment.GetEnvironmentVariable("REDIS_HOST");
var redisPort = int.Parse(Environment.GetEnvironmentVariable("REDIS_PORT") ?? "6379");
var redisPassword = Environment.GetEnvironmentVariable("REDIS_PASSWORD");
var redisUser = Environment.GetEnvironmentVariable("REDIS_USER") ?? "default";

var redisConfigured = !string.IsNullOrWhiteSpace(redisHost)
                   && !string.IsNullOrWhiteSpace(redisPassword);

if (redisConfigured)
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        var configOptions = new ConfigurationOptions
        {
            AbortOnConnectFail   = false,
            ConnectTimeout       = 15000,
            SyncTimeout          = 15000,
            AsyncTimeout         = 15000,
            Ssl                  = true,
            SslHost              = redisHost,
            Password             = redisPassword,
            User                 = redisUser,
            ConnectRetry         = 3,
            ReconnectRetryPolicy = new ExponentialRetry(2000),
        };
        configOptions.EndPoints.Add(redisHost!, redisPort);
        configOptions.CertificateValidation += (_, _, _, errors) =>
            errors == System.Net.Security.SslPolicyErrors.None;
        options.ConfigurationOptions = configOptions;
        options.InstanceName = "ActivityService_";
    });

    // Also register IConnectionMultiplexer for the rate limiter.
    builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
    {
        var cfg = new ConfigurationOptions
        {
            AbortOnConnectFail = false,
            Ssl = true,
            SslHost = redisHost,
            Password = redisPassword,
            User = redisUser,
        };
        cfg.EndPoints.Add(redisHost!, redisPort);
        return ConnectionMultiplexer.Connect(cfg);
    });
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

// DbContext
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    var mgr      = sp.GetRequiredService<IDatabaseConnectionManager>();
    var settings = sp.GetRequiredService<IOptions<DatabaseSettings>>().Value;
    var cs       = mgr.BuildOptimizedConnectionString();

    options.UseNpgsql(cs, npgsql =>
    {
        npgsql.EnableRetryOnFailure(
            maxRetryCount: settings.EfMaxRetryCount,
            maxRetryDelay: TimeSpan.FromSeconds(settings.EfMaxRetryDelaySeconds),
            errorCodesToAdd: null);
        npgsql.CommandTimeout(settings.CommandTimeoutSeconds);
    });
});

var app = builder.Build();

// Startup verification
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    logger.LogInformation("Verifying database connection with backoff retry...");
    try
    {
        var dbVerifier = scope.ServiceProvider.GetRequiredService<IDatabaseStartupVerifier>();
        var dbOk = await dbVerifier.VerifyAsync();
        if (dbOk)
            logger.LogInformation("Database connection successfully verified");
        else
            logger.LogWarning("Database verification returned false - continuing");
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Database verification exception - continuing");
    }

    if (redisConfigured)
    {
        logger.LogInformation("Verifying Redis connection with backoff retry...");
        try
        {
            var redisVerifier = scope.ServiceProvider.GetRequiredService<IRedisStartupVerifier>();
            var cache = scope.ServiceProvider.GetService<IDistributedCache>();
            var redisOk = await redisVerifier.VerifyAsync(cache);
            if (redisOk)
                logger.LogInformation("Redis connected and working successfully");
            else
                logger.LogWarning("Redis verification returned false - continuing");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis verification exception - continuing");
        }
    }
    else
    {
        logger.LogWarning("Redis not configured - running with in-memory cache fallback.");
    }
}

app.UseApiPilotCorrelation();
app.UseApiPilotExceptions();
app.UseMiddleware<ActivityService.API.Middleware.SecurityHeadersMiddleware>();
app.UseCors("ExternalApi");

// Forwarded headers — ForwardLimit=1 + optional known proxies (F-03 pattern).
var forwardedHeaders = new ForwardedHeadersOptions
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
                       Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
    ForwardLimit = 1,
};
foreach (var proxy in (Environment.GetEnvironmentVariable("FORWARDED_HEADERS_KNOWN_PROXIES") ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
{
    if (System.Net.IPAddress.TryParse(proxy, out var ip))
        forwardedHeaders.KnownProxies.Add(ip);
}
app.UseForwardedHeaders(forwardedHeaders);

app.UseRouting();
if (!isDevelopment || string.Equals(Environment.GetEnvironmentVariable("APIPILOT_FORCE_CSRF"), "true", StringComparison.OrdinalIgnoreCase))
{
    app.UseApiPilotCsrfProtection();
}
app.UseApiPilotOriginPolicy();
app.UseApiPilotFetchMetadata();
app.UseApiPilotContentNegotiation();

var enableSwagger = Environment.GetEnvironmentVariable("ENABLE_SWAGGER") == "true";
if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapApiPilotOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<ActivityService.API.Middleware.RateLimitingMiddleware>();

if (!isDevelopment)
{
    app.MapApiPilotCsrf();
}
app.MapControllers();
await app.RunAsync();

static int GetEnvInt(string key, int defaultValue) =>
    int.TryParse(Environment.GetEnvironmentVariable(key), out var v) ? v : defaultValue;

static double GetEnvDouble(string key, double defaultValue) =>
    double.TryParse(Environment.GetEnvironmentVariable(key), out var v) ? v : defaultValue;
