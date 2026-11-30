// filepath: RiskService.API/Program.cs
// Purpose: Boot risk-service — internal abuse/risk decision API (S03 skeleton).
//          No JWT: service-to-service only, X-Api-Key auth on /api/v1/risk/*.

using DotNetEnv;
using RiskService.Application.Common;
using RiskService.Infrastructure.Caching;
using RiskService.Infrastructure.Persistence;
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
using Microsoft.AspNetCore.HttpOverrides;
using Portfolio.Resilience.Extensions;
using Portfolio.Resilience.HttpClient;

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
builder.Services.AddScoped<RiskService.Application.Interfaces.ICorrelationContext,
                           RiskService.API.Adapters.ApiPilotCorrelationContext>();
builder.Services.AddApiPilotExceptions();
builder.Services.AddApiPilotPagination();
builder.Services.AddDataProtection();
builder.Services.AddApiPilotCsrf();
builder.Services.AddApiPilotCookies();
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
    o.DocumentTitle = "Risk Service API";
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
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Request body cap (10 MB)
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 10L * 1024 * 1024);

// 2b. Portfolio.Resilience policies (outbound HTTP only)
var resilienceConfig = builder.Configuration;

var loggerFactory = LoggerFactory.Create(logging => logging.AddConsole());
var structuredLogSink = new RiskService.Infrastructure.Logging.StructuredLogSink(
    loggerFactory.CreateLogger<RiskService.Infrastructure.Logging.StructuredLogSink>());
var inMemoryMetricSink = new Portfolio.Resilience.Sinks.InMemoryMetricSink();
var structuredMetricSink = new RiskService.Infrastructure.Logging.StructuredMetricSink(inMemoryMetricSink);
var sensitiveDataScrubber = new RiskService.Infrastructure.Logging.SensitiveDataScrubber();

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
});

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
builder.Services.AddScoped<RiskService.Application.Interfaces.Messaging.IOutboxEmitter,
                           RiskService.Infrastructure.Outbox.OutboxEmitter>();
builder.Services.AddScoped<RiskService.Infrastructure.Services.RiskDecisionService>();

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
            return errors == System.Net.Security.SslPolicyErrors.None;
        };

        options.ConfigurationOptions = configOptions;
        options.InstanceName = "RiskService_";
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

// Honor X-Forwarded-For/Proto from the edge proxy so logs and audit
// trails see the real client IP instead of the gateway's address.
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
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Risk Service API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseMiddleware<RiskService.API.Middleware.SecurityHeadersMiddleware>();
app.UseHsts();
app.UseHttpsRedirection();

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
