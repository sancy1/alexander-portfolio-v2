using System.Text;
using System.Threading.RateLimiting;
using ApiPilot.AspNetCore.DependencyInjection;
using ApiPilot.AspNetCore.Middleware;
using ApiPilot.AspNetCore.OpenApi;
using ApiPilot.AspNetCore.Serialization;
using ApiPilot.Security.Cookies;
using ApiPilot.Security.Csrf;
using ApiPilot.Security.Origin;
using DotNetEnv;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.IdentityModel.Tokens;
using Portfolio.Resilience.Extensions;
using Portfolio.Resilience.HttpClient;
using SearchService.API.Adapters;
using SearchService.API.HealthChecks;
using SearchService.API.Middleware;
using SearchService.Application.Interfaces;
using SearchService.Application.Interfaces.Indexing;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Application.Interfaces.Services;
using SearchService.Infrastructure.Indexing.Adapters;
using SearchService.Infrastructure.Persistence;
using SearchService.Infrastructure.Repositories;
using SearchService.Infrastructure.Services;
using SearchService.Infrastructure.Workers;
using StackExchange.Redis;

// Load environment variables from .env file
// Try multiple locations: current directory, parent directory, and search-service root
var envPaths = new[]
{
    Path.Combine(Directory.GetCurrentDirectory(), ".env"),
    Path.Combine(Directory.GetCurrentDirectory(), "..", ".env"),
    Path.Combine(Directory.GetCurrentDirectory(), "..", "..", ".env"),
    Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".env"))
};

foreach (var envPath in envPaths)
{
    if (File.Exists(envPath))
    {
        Env.Load(envPath);
        Console.WriteLine($"Loaded .env from: {envPath}");
        break;
    }
}

var builder = WebApplication.CreateBuilder(args);

// Configure Kestrel to listen on port 5298
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5298);
});

// Add services to the container
builder.Services.AddControllers().AddApiPilotJson();
builder.Services.AddApiPilotCorrelation();
builder.Services.AddScoped<ICorrelationContext, ApiPilotCorrelationContext>();
builder.Services.AddApiPilotExceptions();
builder.Services.AddApiPilotPagination();
builder.Services.AddDataProtection();
builder.Services.AddApiPilotCsrf();
builder.Services.AddApiPilotCookies();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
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
    o.DocumentTitle = "Search Service API";
});

// Configure CORS
var allowedOrigins = Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS")?.Split(',') ?? new[] { "http://localhost:3000", "http://localhost:5173" };
var externalCorsOrigins = Environment.GetEnvironmentVariable("EXTERNAL_CORS_ALLOWED_ORIGINS")?.Split(',') ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });

    options.AddPolicy("AllowExternal", policy =>
    {
        policy.WithOrigins(externalCorsOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Configure JWT Authentication
var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET");
if (string.IsNullOrEmpty(jwtSecret))
{
    throw new InvalidOperationException("JWT_SECRET environment variable is required");
}

var jwtIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER") ?? "search-service";
var jwtAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? "portfolio-api";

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
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ClockSkew = TimeSpan.FromMinutes(5)
        };
    });

builder.Services.AddAuthorization();

// Configure Database
var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
if (string.IsNullOrEmpty(databaseUrl))
{
    throw new InvalidOperationException("DATABASE_URL environment variable is required");
}

builder.Services.AddDbContext<SearchDbContext>(options =>
{
    options.UseNpgsql(databaseUrl, npgsqlOptions =>
    {
        npgsqlOptions.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(30),
            errorCodesToAdd: null);
    });
});

// Configure Redis
var redisUrl = Environment.GetEnvironmentVariable("REDIS_URL");
if (!string.IsNullOrEmpty(redisUrl))
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisUrl;
        options.InstanceName = "SearchService:";
    });

    builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
    {
        var configuration = ConfigurationOptions.Parse(redisUrl);
        configuration.AbortOnConnectFail = false;
        return ConnectionMultiplexer.Connect(configuration);
    });
}

// Configure Rate Limiting
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("api", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            factory: partition => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));

    // Stricter rate limiting for anonymous event recording endpoints
    options.AddPolicy("anonymous-events", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            factory: partition => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10, // Much stricter for anonymous event recording
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));
});

// Register Repositories
builder.Services.AddScoped<ISearchDocumentRepository, SearchDocumentRepository>();
builder.Services.AddScoped<ISearchEventRepository, SearchEventRepository>();
builder.Services.AddScoped<ISearchIndexOutboxRepository, SearchIndexOutboxRepository>();
builder.Services.AddScoped<IContentTypeRepository, ContentTypeRepository>();
builder.Services.AddScoped<ISearchClickEventRepository, SearchClickEventRepository>();
builder.Services.AddScoped<IRecentSearchRepository, RecentSearchRepository>();
builder.Services.AddScoped<IRecentlyViewedRepository, RecentlyViewedRepository>();
builder.Services.AddScoped<ISearchSynonymRepository, SearchSynonymRepository>();

// Register Services
builder.Services.AddScoped<ISearchService, SearchService.Infrastructure.Services.SearchService>();
builder.Services.AddScoped<IIndexingService, IndexingService>();
builder.Services.AddScoped<IContentTypeService, ContentTypeService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<RankingService>();
builder.Services.AddScoped<FacetService>();
builder.Services.AddScoped<SuggestionService>();

// Register Content Indexing Adapters
builder.Services.AddSingleton<IContentIndexingAdapter, ProjectIndexingAdapter>();
builder.Services.AddSingleton<IContentIndexingAdapter, BlogIndexingAdapter>();
builder.Services.AddSingleton<IContentIndexingAdapter, SkillIndexingAdapter>();
builder.Services.AddSingleton<IContentIndexingAdapter, PageIndexingAdapter>();

// Register Background Workers
builder.Services.AddHostedService<OutboxWorkerService>();
builder.Services.AddHostedService<ReconciliationWorkerService>();

// Portfolio.Resilience policies (outbound HTTP + database resilience)
builder.Services.AddPortfolioResilience(b =>
{
    b.Options.DefaultPolicy.Logging.ScrubSensitiveData = true;
    foreach (var policy in b.Options.Policies.Values)
    {
        policy.Logging.ScrubSensitiveData = true;
    }

    b.AddPolicy("neon-database", p =>
    {
        p.Retry.MaxAttempts = 5;
        p.Retry.BaseDelayMs = 2000;
        p.Circuit.FailureThreshold = 5;
        p.Circuit.OpenDurationSeconds = 30;
        p.Timeout.TimeoutMs = 15000;
    });

    b.AddPolicy("content-service-api", p =>
    {
        p.Retry.MaxAttempts = 3;
        p.Retry.BaseDelayMs = 200;
        p.Circuit.FailureThreshold = 5;
        p.Circuit.OpenDurationSeconds = 30;
        p.Timeout.TimeoutMs = 10000;
    });
});

// Add Health Checks
builder.Services.AddSearchServiceHealthChecks(builder.Configuration);

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Search Service API v1");
        c.RoutePrefix = string.Empty;
    });
}

app.UseHttpsRedirection();
app.UseApiPilotCorrelation();
app.UseApiPilotExceptions();
app.UseMiddleware<SecurityHeadersMiddleware>();

app.UseCors("AllowFrontend");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// ApiPilot middleware
app.UseApiPilotCsrfProtection();
app.UseApiPilotOriginPolicy();
app.UseApiPilotFetchMetadata();
app.UseApiPilotContentNegotiation();

app.MapControllers();

// Health check endpoints
app.MapSearchServiceHealthChecks();

// Legacy health check endpoint for backward compatibility
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "search-service", timestamp = DateTime.UtcNow }));

app.Run();
