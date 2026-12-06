// File: ProfessionalNetworkService.API/Program.cs
// Purpose: Boot professional-network-service with resilient DB + Redis connectivity.
//          Mirrors project-service wiring (ApiPilot + Portfolio.Resilience + JWT + Redis).

using DotNetEnv;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Portfolio.Resilience.Extensions;
using Portfolio.Resilience.HttpClient;
using ProfessionalNetworkService.Application.Interfaces;
using ProfessionalNetworkService.Application.Interfaces.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Events;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Infrastructure.Persistence;
using ProfessionalNetworkService.Infrastructure.Repositories.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Repositories.Events;
using ProfessionalNetworkService.Infrastructure.Repositories.Recommendations;
using ProfessionalNetworkService.Infrastructure.Services;
using ProfessionalNetworkService.Infrastructure.Services.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Services.Events;
using ProfessionalNetworkService.Infrastructure.Services.Recommendations;
using ProfessionalNetworkService.API.Middleware;
using StackExchange.Redis;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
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
    o.DocumentTitle = "Professional Network Service API";
});

// 2. Database
var connectionString = Environment.GetEnvironmentVariable("DATABASE_URL");
if (string.IsNullOrEmpty(connectionString))
{
    throw new InvalidOperationException("DATABASE_URL environment variable is required");
}

builder.Services.AddDbContext<ProfessionalNetworkDbContext>(options =>
    options.UseNpgsql(connectionString));

// 3. Redis
var redisConnectionString = Environment.GetEnvironmentVariable("REDIS_URL") ?? "localhost:6379";
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var configuration = ConfigurationOptions.Parse(redisConnectionString);
    configuration.AbortOnConnectFail = false;
    return ConnectionMultiplexer.Connect(configuration);
});
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnectionString;
});
builder.Services.AddDistributedMemoryCache();

// 4. JWT Authentication
var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET");
if (string.IsNullOrEmpty(jwtSecret) || jwtSecret.Length < 32)
{
    throw new InvalidOperationException("JWT_SECRET environment variable is required and must be at least 32 characters");
}
var jwtIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER") ?? "professional-network-service";
var jwtAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? "professional-network-service";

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
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

builder.Services.AddAuthorization();

// 5. Portfolio.Resilience
builder.Services.AddPortfolioResilience(b =>
{
    b.AddPolicy("search-service-api", p =>
    {
        p.Retry.MaxAttempts = 3;
        p.Retry.BaseDelayMs = 200;
        p.Circuit.FailureThreshold = 5;
        p.Circuit.OpenDurationSeconds = 30;
        p.Timeout.TimeoutMs = 5000;
    });
});

// 6. Rate Limiting
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("api", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: partition => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        var logger = context.HttpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("RateLimiting");

        logger.LogWarning(
            "Rate limit exceeded. IP: {IP}, Path: {Path}",
            context.HttpContext.Connection.RemoteIpAddress,
            context.HttpContext.Request.Path);

        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            var seconds = (long)Math.Ceiling(retryAfter.TotalSeconds);
            response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            response.Headers["X-RateLimit-Reset"] = DateTimeOffset.UtcNow.AddSeconds(seconds).ToString("o");
        }

        response.Headers["X-RateLimit-Limit"] = "100";
        response.Headers["X-RateLimit-Remaining"] = "0";

        await response.WriteAsync("Too many requests. Please try again later.", cancellationToken);
    };
});

// 7. Security Headers - configured in middleware pipeline below

// 6. Register Repositories (Career Matrix)
builder.Services.AddScoped<ISkillRepository, SkillRepository>();
builder.Services.AddScoped<ISkillGroupRepository, SkillGroupRepository>();
builder.Services.AddScoped<IExperienceRepository, ExperienceRepository>();
builder.Services.AddScoped<ICertificationRepository, CertificationRepository>();
builder.Services.AddScoped<ILearningGoalRepository, LearningGoalRepository>();

// 7. Register Repositories (Recommendations)
builder.Services.AddScoped<IPersonRepository, PersonRepository>();
builder.Services.AddScoped<IRecommendationRepository, RecommendationRepository>();
builder.Services.AddScoped<ITestimonialRepository, TestimonialRepository>();
builder.Services.AddScoped<IEndorsementRepository, EndorsementRepository>();
builder.Services.AddScoped<IMentorRepository, MentorRepository>();
builder.Services.AddScoped<IPeerRepository, PeerRepository>();

// 8. Register Repositories (Events)
builder.Services.AddScoped<IOutboxRepository, OutboxRepository>();

// 8. Register Services (Career Matrix)
builder.Services.AddScoped<ISkillService, SkillService>();
builder.Services.AddScoped<ISkillGroupService, SkillGroupService>();
builder.Services.AddScoped<IExperienceService, ExperienceService>();
builder.Services.AddScoped<ICertificationService, CertificationService>();
builder.Services.AddScoped<ILearningGoalService, LearningGoalService>();

// 9. Register Services (Recommendations)
builder.Services.AddScoped<IPersonService, PersonService>();
builder.Services.AddScoped<IRecommendationService, RecommendationService>();
builder.Services.AddScoped<ITestimonialService, TestimonialService>();
builder.Services.AddScoped<IEndorsementService, EndorsementService>();
builder.Services.AddScoped<IMentorService, MentorService>();
builder.Services.AddScoped<IPeerService, PeerService>();

// 10. Register Event Publisher
builder.Services.AddScoped<EventPublisher>();

// 11. Register Search Index Publisher
builder.Services.AddScoped<ISearchIndexPublisher, SearchIndexPublisher>();
builder.Services.AddHttpClient("search-service", client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
}).AddResilientHandler("search-service-api");

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseCors("ExternalApi");
app.UseRateLimiter();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.UseApiPilotCorrelation();
app.UseApiPilotExceptions();
app.UseApiPilotOriginPolicy();
app.UseApiPilotFetchMetadata();
app.UseApiPilotCsrfProtection();

app.MapControllers();

app.Run();
