// filepath: BlogService.API/Program.cs
// Purpose: Boot blog-service with resilient DB + Redis connectivity.
//          Mirrors blog-service wiring (ApiPilot + Portfolio.Resilience + JWT + Redis).

using DotNetEnv;
using BlogService.Application.Common;
using BlogService.Infrastructure.Caching;
using BlogService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using ApiPilot.AspNetCore.DependencyInjection;
using ApiPilot.AspNetCore.Middleware;
using ApiPilot.AspNetCore.OpenApi;
using ApiPilot.AspNetCore.Serialization;
using ApiPilot.Security.Cookies;
using ApiPilot.Security.Csrf;
using ApiPilot.Security.Origin;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using Portfolio.Resilience.Extensions;
using Portfolio.Resilience.HttpClient;
using System.Security.Cryptography;
using System.Text;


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
builder.Services.AddScoped<BlogService.Application.Interfaces.ICorrelationContext,
                           BlogService.API.Adapters.ApiPilotCorrelationContext>();
builder.Services.AddApiPilotExceptions();
builder.Services.AddApiPilotPagination();
builder.Services.AddDataProtection(); // required by AddApiPilotCsrf's DataProtectionCsrfTokenSigner
builder.Services.AddApiPilotCsrf();
builder.Services.AddApiPilotCookies();
builder.Services.AddCors(options =>
{
    // S30: /api/v1/external/* — browser origins restricted to EXTERNAL_CORS_ALLOWED_ORIGINS.
    // Server-to-server clients (no Origin header) are unaffected.
    options.AddPolicy("ExternalApi", policy =>
    {
        var origins = (Environment.GetEnvironmentVariable("EXTERNAL_CORS_ALLOWED_ORIGINS") ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (origins.Length > 0)
        {
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
        }
        // No origins configured → policy exists but grants nothing (secure default).
    });
});
builder.Services.AddApiPilotOriginPolicy(options =>
{
    options.Enabled = true;
    // Allowed origins are configured via CORS_ALLOWED_ORIGINS (comma-separated).
    // No hardcoded origins; secure default is to permit none when unset.
    var allowedOrigins = (Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS") ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    foreach (var origin in allowedOrigins)
    {
        options.AllowedOrigins.Add(origin);
    }
    options.AllowSameOrigin = true;
    // Allow requests with no Origin header (Postman, curl, mobile apps, server-to-server).
    // JWT auth uses the Authorization header (not cookies), so there is no ambient-authority
    // CSRF risk from a missing Origin. Browsers always send Origin on cross-origin requests
    // and those are still validated against AllowedOrigins above.
    options.AllowMissingOrigin = true;
    options.AllowRefererFallback = false;
    options.MatchMode = ApiPilot.Security.Origin.OriginMatchMode.Exact;
    options.RejectionCode = "CSRF_ORIGIN_REJECTED";
});
builder.Services.AddApiPilotFetchMetadata();
builder.Services.AddApiPilotOpenApi(o =>
{
    o.DocumentTitle = "Blog Service API";
});

// Configure CSRF - disable for development to allow API testing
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

// S42/M-07: asymmetric JWT via JWKS (RS256/ES256) with HS256 fallback.
// JWT_ALLOW_HS256=false sunsets the shared-secret path once all tokens are RS256.
var allowHs256 = !string.Equals(
    Environment.GetEnvironmentVariable("JWT_ALLOW_HS256") ?? builder.Configuration["Jwt:AllowHs256"],
    "false", StringComparison.OrdinalIgnoreCase);
var jwksUrl = Environment.GetEnvironmentVariable("JWKS_URL") ?? builder.Configuration["Jwt:JwksUrl"];
var signingKeys = new List<Microsoft.IdentityModel.Tokens.SecurityKey>();
if (allowHs256)
{
    signingKeys.Add(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)));
}
if (!string.IsNullOrWhiteSpace(jwksUrl))
{
    try
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        var jwksJson = await http.GetStringAsync(jwksUrl);
        using var doc = System.Text.Json.JsonDocument.Parse(jwksJson);
        foreach (var k in doc.RootElement.GetProperty("keys").EnumerateArray())
        {
            if (k.GetProperty("kty").GetString() != "RSA") continue;
            var n = Base64UrlEncoder.DecodeBytes(k.GetProperty("n").GetString()!);
            var e = Base64UrlEncoder.DecodeBytes(k.GetProperty("e").GetString()!);
            var rsa = RSA.Create();
            rsa.ImportParameters(new RSAParameters { Modulus = n, Exponent = e });
            signingKeys.Insert(0, new RsaSecurityKey(rsa)
            {
                KeyId = k.TryGetProperty("kid", out var kid) ? kid.GetString() : null,
            });
        }
    }
    catch (Exception ex)
    {
        // JWKS unreachable at startup — HS256 fallback still works; log and continue.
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
    })
    // S28: X-API-Key scheme for /api/v1/external/* — separate from JWT.
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions,
               BlogService.API.Security.ApiKeyAuthHandler>(
        BlogService.API.Security.ApiKeyAuthHandler.SchemeName, _ => { });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Admin", policy => policy.RequireRole("Admin"));
    options.AddPolicy("User", policy => policy.RequireRole("User"));
    options.AddPolicy("Author", policy => policy.RequireRole("User", "Admin"));
    options.AddPolicy("OwnerOnly", policy =>
        policy.AddRequirements(new BlogService.API.Security.OwnerOnlyRequirement()));
    options.AddPolicy("AdminOnly", policy =>
        policy.AddRequirements(new BlogService.API.Security.AdminOnlyRequirement()));
    options.AddPolicy("UserOrAdmin", policy =>
        policy.AddRequirements(new BlogService.API.Security.UserOrAdminRequirement()));
    // S28: external API — requires a valid X-API-Key principal (any scope; per-endpoint scope checks via IApiKeyContext).
    options.AddPolicy("ExternalApi", policy =>
        policy.AddAuthenticationSchemes(BlogService.API.Security.ApiKeyAuthHandler.SchemeName)
              .RequireAuthenticatedUser());
});

// S04: auth context, security event logging, authorization handlers, rate limiter
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<BlogService.Application.Interfaces.IAuthContext,
                           BlogService.API.Security.AuthContextAccessor>();
builder.Services.AddSingleton<BlogService.Application.Interfaces.ISecurityEventLogger,
                              BlogService.API.Security.SecurityEventLogger>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler,
                           BlogService.API.Security.OwnerOnlyHandler>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler,
                           BlogService.API.Security.AdminOnlyHandler>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler,
                           BlogService.API.Security.UserOrAdminHandler>();
builder.Services.AddSingleton<BlogService.Application.Interfaces.IRateLimiter>(sp =>
{
    var redis = sp.GetService<StackExchange.Redis.IConnectionMultiplexer>();
    var logger = sp.GetRequiredService<ILogger<BlogService.Infrastructure.Security.RedisRateLimiter>>();
    return new BlogService.Infrastructure.Security.RedisRateLimiter(redis, logger);
});

// 2b. Portfolio.Resilience policies (outbound HTTP only - never own-database queries)
var resilienceConfig = builder.Configuration;

// Create custom log sink, metric sink, and event scrubber
var loggerFactory = LoggerFactory.Create(logging => logging.AddConsole());
var structuredLogSink = new BlogService.Infrastructure.Logging.StructuredLogSink(
    loggerFactory.CreateLogger<BlogService.Infrastructure.Logging.StructuredLogSink>());
var inMemoryMetricSink = new Portfolio.Resilience.Sinks.InMemoryMetricSink();
var structuredMetricSink = new BlogService.Infrastructure.Logging.StructuredMetricSink(inMemoryMetricSink);
var sensitiveDataScrubber = new BlogService.Infrastructure.Logging.SensitiveDataScrubber();

builder.Services.AddPortfolioResilience(b =>
{
    // Register custom log sink for structured logging
    b.AddLogSink(structuredLogSink);

    // Register custom metric sink
    b.AddMetricSink(structuredMetricSink);

    // Enable sensitive data scrubbing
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

    b.AddPolicy("ai-studio-api", p =>
    {
        p.Retry.MaxAttempts = 2;
        p.Retry.BaseDelayMs = 500;
        p.Circuit.FailureThreshold = 3;
        p.Circuit.OpenDurationSeconds = 60;
        p.Timeout.TimeoutMs = 120000;
    });

    b.AddPolicy("imagekit-api", p =>
    {
        p.Retry.MaxAttempts = 3;
        p.Retry.BaseDelayMs = 200;
        p.Circuit.FailureThreshold = 5;
        p.Circuit.OpenDurationSeconds = 30;
        p.Timeout.TimeoutMs = 30000;
    });

    b.AddPolicy("search-service-api", p =>
    {
        p.Retry.MaxAttempts = 3;
        p.Retry.BaseDelayMs = 200;
        p.Circuit.FailureThreshold = 5;
        p.Circuit.OpenDurationSeconds = 30;
        p.Timeout.TimeoutMs = 5000;
    });
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    // S31: document the X-API-Key scheme used by /api/v1/external/*.
    c.AddSecurityDefinition("ApiKey", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "X-API-Key",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description = "Blog external API key (bp_live_... / bp_test_...)",
    });
    // Apply the ApiKey requirement only to /api/v1/external/* operations.
    c.DocumentFilter<BlogService.API.Swagger.ExternalApiKeyDocumentFilter>();
});

// S04: global request body cap (10 MB) — media uploads get their own limits later.
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 10L * 1024 * 1024);

// 2. Database settings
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

// 3. Resilience services
builder.Services.AddSingleton<IDatabaseConnectionManager, DatabaseConnectionManager>();
builder.Services.AddSingleton<IDatabaseStartupVerifier, DatabaseStartupVerifier>();
builder.Services.AddScoped<BlogService.Application.Interfaces.Messaging.IOutboxEmitter,
                           BlogService.Infrastructure.Outbox.OutboxEmitter>();

// Inbound event pipeline: inbox staging -> registry -> handlers (S03 member sync)
builder.Services.AddScoped<BlogService.Application.Interfaces.Messaging.IInboxProcessor,
                           BlogService.Infrastructure.Inbox.InboxProcessor>();
builder.Services.AddScoped<BlogService.Application.Interfaces.Events.IEventHandlerRegistry,
                           BlogService.Infrastructure.Events.EventHandlerRegistry>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.MemberSyncService>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.PostService>();
builder.Services.AddScoped<BlogService.Application.Interfaces.ISearchIndexPublisher,
                           BlogService.Infrastructure.Services.SearchIndexPublisher>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.EngagementService>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.CommentService>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.ModerationService>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.AchievementService>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.CollectionService>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.ApiKeyService>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.IdempotencyService>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.MediaService>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.ImageKitService>();
builder.Services.AddScoped<BlogService.Infrastructure.Services.ApiKeyRateLimitService>();
builder.Services.AddScoped<BlogService.API.Security.IApiKeyContext,
                           BlogService.API.Security.ApiKeyContextAccessor>();
builder.Services.AddSingleton<BlogService.Application.Interfaces.IContentSanitizer,
                              BlogService.Infrastructure.Security.HtmlContentSanitizer>();
builder.Services.AddScoped<BlogService.Application.Interfaces.Events.IEventHandler,
                           BlogService.Infrastructure.Events.Handlers.SocialUserRegisteredHandler>();
builder.Services.AddScoped<BlogService.Application.Interfaces.Events.IEventHandler,
                           BlogService.Infrastructure.Events.Handlers.SocialUserLoggedInHandler>();
builder.Services.AddScoped<BlogService.Application.Interfaces.Events.IEventHandler,
                           BlogService.Infrastructure.Events.Handlers.SocialUserProfileUpdatedHandler>();
builder.Services.AddScoped<BlogService.Application.Interfaces.Events.IEventHandler,
                           BlogService.Infrastructure.Events.Handlers.SocialUserSoftDeletedHandler>();
builder.Services.AddScoped<BlogService.Application.Interfaces.Events.IEventHandler,
                           BlogService.Infrastructure.Events.Handlers.SocialUserPermanentlyDeletedHandler>();
builder.Services.AddHostedService<BlogService.Infrastructure.BackgroundServices.AuthInboxPollerJob>();
builder.Services.AddHostedService<BlogService.Infrastructure.BackgroundServices.ScheduledPostPublisherJob>();
builder.Services.AddHostedService<BlogService.Infrastructure.BackgroundServices.PostStatsRollupJob>();

// Named HttpClient for auth-service with resilience handler (member sync, profile lookups)
var authServiceUrl = Environment.GetEnvironmentVariable("AUTH_SERVICE_URL") ?? "http://localhost:5000";
builder.Services.AddHttpClient("auth-service", client =>
{
    client.BaseAddress = new Uri(authServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(10);
})
.AddResilientHandler("auth-service-api");

// Named HttpClient for ai-studio (Python FastAPI) — blog<->AI generation pipeline.
// Long timeout policy: generation jobs are slow; circuit opens after 3 failures/60s.
var aiStudioUrl = Environment.GetEnvironmentVariable("AI_STUDIO_URL") ?? "http://localhost:8000";
builder.Services.AddHttpClient("ai-studio", client =>
{
    client.BaseAddress = new Uri(aiStudioUrl);
    client.Timeout = TimeSpan.FromSeconds(120);
})
.AddResilientHandler("ai-studio-api");

// Named HttpClient for ImageKit uploads (blog media, folder "blog")
builder.Services.AddHttpClient("imagekit-api", client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
})
.AddResilientHandler("imagekit-api");

// Named HttpClient for SSRF-guarded URL import (S36) — no base address,
// per-request absolute URLs; redirects handled manually in UrlImportService.
builder.Services.AddHttpClient("url-import", client =>
{
    client.Timeout = BlogService.Infrastructure.Services.UrlImportService.Timeout;
    client.MaxResponseContentBufferSize = BlogService.Infrastructure.Services.UrlImportService.MaxBytes;
});
builder.Services.AddScoped<BlogService.Infrastructure.Services.UrlImportService>();

// Named HttpClient for search-service index event publishing (POST /api/v1/index/events)
builder.Services.AddHttpClient("search-service", client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
})
.AddResilientHandler("search-service-api");

// Named HttpClient for risk-service (S30 abuse escalation events)
var riskServiceUrl = Environment.GetEnvironmentVariable("RISK_SERVICE_URL") ?? "http://localhost:5100";
builder.Services.AddHttpClient("risk-service", client =>
{
    client.BaseAddress = new Uri(riskServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddSingleton<IRedisConnectionManager, RedisConnectionManager>();
builder.Services.AddSingleton<IRedisStartupVerifier, RedisStartupVerifier>();

// 4. DbContext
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

// 5. Redis Setup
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
            // Enforce TLS certificate validation. Do not trust invalid certificates.
            return errors == System.Net.Security.SslPolicyErrors.None;
        };

        options.ConfigurationOptions = configOptions;
        options.InstanceName = "BlogService_";
    });
}
else
{
    Console.WriteLine("[Warning] Redis not configured. Falling back to AddDistributedMemoryCache().");
    builder.Services.AddDistributedMemoryCache();
}

var app = builder.Build();

// 6. Startup verification
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    // DB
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

    // Redis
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
app.UseMiddleware<BlogService.API.Middleware.SecurityHeadersMiddleware>();

// Honor X-Forwarded-For/Proto from the edge proxy so rate limiting and audit
// logs see the real client IP instead of the gateway's address.
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
                       Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto
});

app.UseRouting();
if (!isDevelopment)
{
    app.UseApiPilotCsrfProtection();
}
app.UseApiPilotOriginPolicy();
app.UseApiPilotFetchMetadata();
app.UseApiPilotContentNegotiation();

// Swagger - gated behind ENABLE_SWAGGER with basic auth (no fallback)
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
                catch { /* Invalid base64 handling */ }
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
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Blog Service API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseHsts();
app.UseHttpsRedirection();
app.UseMiddleware<BlogService.API.Middleware.RateLimitingMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<BlogService.API.Middleware.ExternalRateLimitMiddleware>();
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
