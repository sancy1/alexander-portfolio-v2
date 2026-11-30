// File: ActivityService.API/Middleware/RateLimitingMiddleware.cs
// Purpose: Rate limiting for sensitive endpoints. Per-user buckets for
//          authenticated routes; IP buckets for anonymous/service routes.

using Microsoft.Extensions.DependencyInjection;
using ActivityService.Application.Interfaces;

namespace ActivityService.API.Middleware;

public class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RateLimitingMiddleware> _logger;
    private readonly IRateLimiter _rateLimiter;

    private sealed record RateRule(string Prefix, int MaxRequests, TimeSpan Window, bool PerUser);

    private static readonly RateRule[] Rules =
    [
        // Specific subpaths first — FirstOrDefault wins on prefix match order.
        new("/api/v1/activity/stats", 60, TimeSpan.FromMinutes(1), true),
        new("/api/v1/activity/trend", 60, TimeSpan.FromMinutes(1), true),
        new("/api/v1/activity/breakdown", 60, TimeSpan.FromMinutes(1), true),
        new("/api/v1/activity/day-groups", 60, TimeSpan.FromMinutes(1), true),
        new("/api/v1/activity", 120, TimeSpan.FromMinutes(1), true),
        new("/api/v1/health", 60, TimeSpan.FromMinutes(1), false),
    ];

    public RateLimitingMiddleware(
        RequestDelegate next,
        ILogger<RateLimitingMiddleware> logger,
        IRateLimiter rateLimiter)
    {
        _next = next;
        _logger = logger;
        _rateLimiter = rateLimiter;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var rule = Rules.FirstOrDefault(r => path.StartsWith(r.Prefix, StringComparison.OrdinalIgnoreCase));

        if (rule is null)
        {
            await _next(context);
            return;
        }

        var bucketKey = await ResolveBucketKeyAsync(context, rule.PerUser);
        var allowed = await _rateLimiter.TryAcquireAsync(
            "endpoint", $"{bucketKey}|{rule.Prefix}", rule.MaxRequests, rule.Window, context.RequestAborted);

        if (!allowed)
        {
            _logger.LogWarning("Rate limit exceeded for {Path} bucket {Bucket}", path, bucketKey);
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers["Retry-After"] = "60";
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync("{\"message\":\"Too many requests. Please try again later.\"}");
            return;
        }

        await _next(context);
    }

    private static async Task<string> ResolveBucketKeyAsync(HttpContext context, bool perUser)
    {
        if (perUser)
        {
            var auth = context.RequestServices.GetService<IAuthContext>();
            var userId = auth?.Current.UserId ?? Guid.Empty;
            if (userId != Guid.Empty)
            {
                return $"user:{userId}";
            }
        }

        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return $"ip:{ip}";
    }
}
