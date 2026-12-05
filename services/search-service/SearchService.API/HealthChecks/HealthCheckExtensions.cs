using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SearchService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace SearchService.API.HealthChecks;

public static class HealthCheckExtensions
{
    public static IServiceCollection AddSearchServiceHealthChecks(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHealthChecks()
            .AddDbContextCheck<SearchDbContext>(
                name: "database",
                failureStatus: HealthStatus.Unhealthy,
                tags: new[] { "ready", "db" })
            .AddCheck("self", () => HealthCheckResult.Healthy("Search Service is running"), tags: new[] { "live" });

        // Add Redis health check if configured
        var redisUrl = configuration["REDIS_URL"];
        if (!string.IsNullOrEmpty(redisUrl))
        {
            services.AddHealthChecks()
                .AddRedis(redisUrl, name: "redis", failureStatus: HealthStatus.Degraded, tags: new[] { "ready", "cache" });
        }

        return services;
    }

    public static WebApplication MapSearchServiceHealthChecks(this WebApplication app)
    {
        // Liveness probe - checks if the service is running
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("live"),
            ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
        });

        // Readiness probe - checks if the service is ready to accept traffic
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
        });

        // Detailed health check - includes all checks
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
        });

        return app;
    }
}

public static class UIResponseWriter
{
    public static Task WriteHealthCheckUIResponse(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";

        var result = new
        {
            status = report.Status.ToString(),
            totalDuration = report.TotalDuration.TotalMilliseconds,
            entries = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration.TotalMilliseconds,
                exception = e.Value.Exception?.Message,
                data = e.Value.Data
            })
        };

        return context.Response.WriteAsJsonAsync(result);
    }
}
