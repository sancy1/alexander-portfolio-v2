// File: ProjectService.API/Program.cs
// Purpose: Boot project-service with resilient DB + Redis connectivity.
//          Mirrors blog-service wiring (ApiPilot + Portfolio.Resilience + JWT + Redis).

using DotNetEnv;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Portfolio.Resilience.Extensions;
using Portfolio.Resilience.HttpClient;
using ProjectService.Application.Common;
using ProjectService.Application.Interfaces;
using ProjectService.Application.Interfaces.Events;
using ProjectService.Application.Interfaces.Messaging;
using ProjectService.Infrastructure.Caching;
using ProjectService.Infrastructure.Events;
using ProjectService.Infrastructure.Inbox;
using ProjectService.Infrastructure.Logging;
using ProjectService.Infrastructure.Outbox;
using ProjectService.Infrastructure.Persistence;
using ProjectService.Infrastructure.Security;
using ProjectService.Infrastructure.Services;
using StackExchange.Redis;
using System.Security.Cryptography;
using System.Text;
using ApiPilot.AspNetCore.DependencyInjection;
using ApiPilot.AspNetCore.Middleware;
using ApiPilot.AspNetCore.OpenApi;
using ApiPilot.AspNetCore.Serialization;
using ApiPilot.Security.Cookies;
using ApiPilot.Security.Csrf;
using ApiPilot.Security.Origin;

// 1. Load .env
var envCandidates = new[]
{
    Path.Combine(Directory.GetCurrentDirectory(), ".env"),
    Path.Combine(AppContext.BaseDirectory, ".env"),
    Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".env")),
    Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", ".env"))
};

foreach (var path in envCandidates)
{
    if (File.Exists(path))
    {
        Env.Load(path);
        Console.WriteLine("Loaded .env from: " + path);
        break;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables();
builder.Services.AddControllers().AddApiPilotJson();
builder.Services.AddApiPilotCorrelation();
builder.Services.AddScoped<ICorrelationContext, ProjectService.API.Adapters.ApiPilotCorrelationContext>();
builder.Services.AddApiPilotExceptions();
builder.Services.AddApiPilotPagination();
builder.Services.AddDataProtection();
builder.Services.AddApiPilotCsrf();
builder.Services.AddApiPilotCookies();
builder.Services.AddCors(options =>
{
    options.AddPolicy("ExternalApi", policy =>
    {
        var origins = (Environment.GetEnvironmentVariable("EXTERNAL_CORS_ALLOWED_ORIGINS") ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (origins.Length > 0)
        {
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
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
    options.MatchMode = ApiPilot.Security.Origin.OriginMatchMode.Exact;
    options.RejectionCode = "CSRF_ORIGIN_REJECTED";
});
builder.Services.AddApiPilotFetchMetadata();
builder.Services.AddApiPilotOpenApi(o =>
{
    o.DocumentTitle = "Project Service API";
});

var isDevelopment = builder.Environment.IsDevelopment();
if (!isDevelopment)
{
    builder.Services.AddApiPilotCsrf();
}
else
{
    Console.WriteLine("Development mode: CSRF protection disabled for API testing");
}

builder.Services.AddSwaggerGen();

// JWT Authentication - fail fast if secret is missing or too weak.
var jwtKey = Environment.GetEnvironmentVariable("JWT_SECRET")
    ?? builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT_SECRET is not set. Check .env");
if (jwtKey.Length < 32)
{
    throw new InvalidOperationException("JWT_SECRET must be at least 32 characters.");
}
var jwtIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER") ?? builder.Configuration["Jwt:Issuer"] ?? "auth-service";
var jwtAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? builder.Configuration["Jwt:Audience"] ?? "portfolio-api";

// Asymmetric JWT via JWKS (RS256/ES256) with HS256 fallback.
// HS256 is OFF by default when JWKS is configured — the symmetric secret should
// only be a dev fallback, never an alternate signing path in production (F-05).
// Set JWT_ALLOW_HS256=true explicitly to re-enable.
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

// JWKS key rotation via ConfigurationManager — handles fetching, caching, and
// automatic refresh. Free, open-source, part of Microsoft.IdentityModel.
// See: https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet
IConfigurationManager<OpenIdConnectConfiguration>? jwksConfigManager = null;
if (!string.IsNullOrWhiteSpace(jwksUrl))
{
    jwksConfigManager = new ConfigurationManager<OpenIdConnectConfiguration>(
        jwksUrl,
        new OpenIdConnectConfigurationRetriever(),
        new HttpDocumentRetriever { RequireHttps = !isDevelopment }
    );
    builder.Services.AddSingleton(jwksConfigManager);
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
            IssuerSigningKeys = signingKeys, // HS256 fallback only
            ClockSkew = TimeSpan.Zero
        };
        if (jwksConfigManager is not null)
        {
            options.ConfigurationManager = jwksConfigManager;
        }
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Admin", policy => policy.RequireRole("Admin"));
    options.AddPolicy("User", policy => policy.RequireRole("User"));
    options.AddPolicy("UserOrAdmin", policy =>
        policy.AddRequirements(new ProjectService.API.Security.UserOrAdminRequirement()));
});

// Auth context, security event logging, authorization handlers, rate limiter
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuthContext, ProjectService.API.Security.AuthContextAccessor>();
builder.Services.AddSingleton<ISecurityEventLogger, ProjectService.API.Security.SecurityEventLogger>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler,
                           ProjectService.API.Security.AdminOnlyHandler>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler,
                           ProjectService.API.Security.UserOrAdminHandler>();
builder.Services.AddSingleton<IRateLimiter>(sp =>
{
    var redis = sp.GetService<StackExchange.Redis.IConnectionMultiplexer>();
    var logger = sp.GetRequiredService<ILogger<RedisRateLimiter>>();
    return new RedisRateLimiter(redis, logger);
});

// Portfolio.Resilience policies (outbound HTTP only - never own-database queries)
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

    b.AddPolicy("auth-service-api", p =>
    {
        p.Retry.MaxAttempts = 3;
        p.Retry.BaseDelayMs = 200;
        p.Circuit.FailureThreshold = 5;
        p.Circuit.OpenDurationSeconds = 30;
        p.Timeout.TimeoutMs = 10000;
    });

    b.AddPolicy("imagekit-api", p =>
    {
        p.Retry.MaxAttempts = 3;
        p.Retry.BaseDelayMs = 200;
        p.Circuit.FailureThreshold = 5;
        p.Circuit.OpenDurationSeconds = 30;
        p.Timeout.TimeoutMs = 30000;
    });

    b.AddPolicy("demo-proxy-api", p =>
    {
        p.Retry.MaxAttempts = 2;
        p.Retry.BaseDelayMs = 300;
        p.Circuit.FailureThreshold = 3;
        p.Circuit.OpenDurationSeconds = 60;
        p.Timeout.TimeoutMs = 8000;  // plan §4: 8s timeout
        p.Bulkhead.MaxConcurrency = 20;
    });

    b.AddPolicy("media-cdn-api", p =>
    {
        p.Retry.MaxAttempts = 1;
        p.Retry.BaseDelayMs = 200;
        p.Circuit.FailureThreshold = 3;
        p.Circuit.OpenDurationSeconds = 30;
        p.Timeout.TimeoutMs = 3000;  // plan §4: 3s timeout → placeholder
    });

    b.AddPolicy("facet-cache-api", p =>
    {
        p.Retry.MaxAttempts = 1;
        p.Retry.BaseDelayMs = 100;
        p.Circuit.FailureThreshold = 5;
        p.Circuit.OpenDurationSeconds = 60;
        p.Timeout.TimeoutMs = 5000;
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
builder.Services.AddScoped<IOutboxEmitter, OutboxEmitter>();

// Inbound event pipeline: inbox staging -> registry -> handlers (reserved for future producers)
builder.Services.AddScoped<IInboxProcessor, InboxProcessor>();
builder.Services.AddScoped<IEventHandlerRegistry, EventHandlerRegistry>();
builder.Services.AddSingleton<IContentSanitizer, HtmlContentSanitizer>();

// Project showcase services
builder.Services.AddScoped<IProjectQueryService, ProjectQueryService>();
builder.Services.AddScoped<IProjectAdminService, ProjectAdminService>();
builder.Services.AddScoped<ISearchIndexPublisher, SearchIndexPublisher>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IDemoService, DemoService>();
builder.Services.AddScoped<MediaService>();
builder.Services.AddScoped<ImageKitService>();

// Named HttpClient for ImageKit uploads (project media, folder "projects")
builder.Services.AddHttpClient("imagekit-api", client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
})
.AddResilientHandler("imagekit-api");

// Named HttpClient for demo proxy queries — per-project live demo backends.
// BaseAddress is unused; each call targets the project's configured endpoint.
builder.Services.AddHttpClient("demo-proxy", client =>
{
    client.Timeout = TimeSpan.FromSeconds(8);
})
.AddResilientHandler("demo-proxy-api");
// Named HttpClient for search-service index event publishing (POST /api/v1/index/events)
builder.Services.AddHttpClient("search-service", client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
})
.AddResilientHandler("search-service-api");


builder.Services.AddSingleton<IRedisConnectionManager, RedisConnectionManager>();
builder.Services.AddSingleton<IRedisStartupVerifier, RedisStartupVerifier>();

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

// Redis Setup
var redisHost = Environment.GetEnvironmentVariable("REDIS_HOST");
var redisPort = int.Parse(Environment.GetEnvironmentVariable("REDIS_PORT") ?? "6379");
var redisPassword = Environment.GetEnvironmentVariable("REDIS_PASSWORD");
var redisUser = Environment.GetEnvironmentVariable("REDIS_USER") ?? "default";

var redisConfigured = !string.IsNullOrWhiteSpace(redisHost)
                   && !string.IsNullOrWhiteSpace(redisPassword);

if (redisConfigured)
{
    Console.WriteLine("Redis configured: " + redisHost + ":" + redisPort);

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
        {
            return errors == System.Net.Security.SslPolicyErrors.None;
        };

        options.ConfigurationOptions = configOptions;
        options.InstanceName = "ProjectService_";
    });
}
else
{
    Console.WriteLine("[Warning] Redis not configured. Falling back to AddDistributedMemoryCache().");
    builder.Services.AddDistributedMemoryCache();
}

var app = builder.Build();

// Startup verification
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    logger.LogInformation("Verifying Neon database connection with backoff retry...");
    try
    {
        var dbVerifier = scope.ServiceProvider.GetRequiredService<IDatabaseStartupVerifier>();
        var dbOk = await dbVerifier.VerifyAsync();
        if (dbOk)
            logger.LogInformation("Neon database connection successfully verified");
        else
            logger.LogWarning("Neon database verification returned false - continuing");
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
app.UseMiddleware<ProjectService.API.Middleware.SecurityHeadersMiddleware>();

var forwardedHeaders = new ForwardedHeadersOptions
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
                       Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
    // Only trust a single proxy hop; set FORWARDED_HEADERS_KNOWN_PROXIES to the
    // platform proxy IPs/CIDRs in production so client-supplied XFF is ignored (F-03).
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
if (!isDevelopment)
{
    app.UseApiPilotCsrfProtection();
}
app.UseApiPilotOriginPolicy();
app.UseApiPilotFetchMetadata();
app.UseApiPilotContentNegotiation();

var enableSwagger = Environment.GetEnvironmentVariable("ENABLE_SWAGGER") == "true";
if (enableSwagger)
{
    app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/swagger"))
        {
            var expectedUser = Environment.GetEnvironmentVariable("SWAGGER_ADMIN_USER");
            var expectedPass = Environment.GetEnvironmentVariable("SWAGGER_ADMIN_PASSWORD");

            if (string.IsNullOrEmpty(expectedUser) || string.IsNullOrEmpty(expectedPass))
            {
                context.Response.StatusCode = 500;
                context.Response.ContentType = "text/plain";
                await context.Response.WriteAsync("Swagger access is not configured. Contact administrator.");
                return;
            }

            var authHeader = context.Request.Headers["Authorization"].ToString();
            if (authHeader.StartsWith("Basic "))
            {
                try
                {
                    var encodedCredentials = authHeader.Substring(6).Trim();
                    var credentials = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(encodedCredentials)).Split(':');
                    if (credentials.Length == 2 &&
                        FixedTimeEquals(credentials[0], expectedUser) &&
                        FixedTimeEquals(credentials[1], expectedPass))
                    {
                        await next.Invoke();
                        return;
                    }
                }
                catch { }
            }

            context.Response.StatusCode = 401;
            context.Response.Headers.Append("WWW-Authenticate", "Basic realm=\"Secure Swagger Documentation\"");
            context.Response.ContentType = "text/plain";
            await context.Response.WriteAsync("Unauthorized access to API documentation.");
            return;
        }

        await next.Invoke();
    });

    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Project Service API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseHsts();
app.UseHttpsRedirection();
app.UseMiddleware<ProjectService.API.Middleware.RateLimitingMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.UseCors();

if (!isDevelopment)
{
    app.MapApiPilotCsrf();
}
app.MapControllers();
app.MapApiPilotOpenApi();
await app.RunAsync();

static int GetEnvInt(string key, int defaultValue) =>
    int.TryParse(Environment.GetEnvironmentVariable(key), out var val) ? val : defaultValue;

static double GetEnvDouble(string key, double defaultValue) =>
    double.TryParse(Environment.GetEnvironmentVariable(key), out var val) ? val : defaultValue;

static bool FixedTimeEquals(string a, string b)
{
    if (a.Length != b.Length) return false;
    var diff = 0;
    for (var i = 0; i < a.Length; i++)
    {
        diff |= a[i] ^ b[i];
    }
    return diff == 0;
}
