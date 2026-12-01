// File: ProjectService.API/Middleware/RateLimitingMiddleware.cs
// Purpose: Rate limiting for sensitive endpoints (S04).
//          Delegates to IRateLimiter — Redis sliding window (blog:ratelimit:*)
//          with in-memory fallback when Redis is unavailable.
// Layer: API

using Microsoft.Extensions.DependencyInjection;
using ProjectService.Application.Interfaces;

namespace ProjectService.API.Middleware;

public class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RateLimitingMiddleware> _logger;
    private readonly IRateLimiter _rateLimiter;

    private sealed record RateRule(string Prefix, int MaxRequests, TimeSpan Window, bool PerUser);

    // path prefix -> (max requests, window, per-user?). Most-specific prefixes first.
    private static readonly RateRule[] Rules =
    [
        new("/api/v1/outbox/pending", 60, TimeSpan.FromMinutes(1), false),
        new("/api/v1/outbox/ack", 60, TimeSpan.FromMinutes(1), false),
        new("/api/v1/outbox/status", 60, TimeSpan.FromMinutes(1), false),
        new("/api/v1/admin", 30, TimeSpan.FromMinutes(1), false),
        // Demo endpoints are public + proxied — tight per-IP cap (F-01).
        new("/api/v1/projects/", 30, TimeSpan.FromMinutes(1), false),
        new("/api/v1/projects", 120, TimeSpan.FromMinutes(1), false),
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
