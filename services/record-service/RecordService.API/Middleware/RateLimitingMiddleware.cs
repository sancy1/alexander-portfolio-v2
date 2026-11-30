// File: RecordService.API/Middleware/RateLimitingMiddleware.cs
// Purpose: Rate limiting for sensitive endpoints (S04).
//          Delegates to IRateLimiter — Redis sliding window (blog:ratelimit:*)
//          with in-memory fallback when Redis is unavailable.
// Layer: API

using RecordService.Application.Interfaces;

namespace RecordService.API.Middleware;

public class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RateLimitingMiddleware> _logger;
    private readonly IRateLimiter _rateLimiter;

    // path prefix -> (max requests, window)
    private static readonly (string Prefix, int MaxRequests, TimeSpan Window)[] Rules =
    [
        ("/api/v1/outbox/pending", 60, TimeSpan.FromMinutes(1)),
        ("/api/v1/outbox/ack", 60, TimeSpan.FromMinutes(1)),
        ("/api/v1/outbox/status", 60, TimeSpan.FromMinutes(1)),
        ("/api/v1/admin", 30, TimeSpan.FromMinutes(1)),
        ("/api/v1/posts", 60, TimeSpan.FromMinutes(1)),
        ("/api/v1/comments", 30, TimeSpan.FromMinutes(1)),
        ("/api/v1/media", 10, TimeSpan.FromMinutes(1)),
        ("/api/v1/api-keys", 10, TimeSpan.FromMinutes(1)),
        ("/api/v1/analytics/track", 30, TimeSpan.FromMinutes(1)),
        ("/api/v1/internal", 120, TimeSpan.FromMinutes(1)),
        // Public newsletter endpoints — subscribe triggers outbound email, so keep tight.
        ("/api/v1/blog/newsletter/subscribe", 5, TimeSpan.FromMinutes(1)),
        ("/api/v1/blog/newsletter", 30, TimeSpan.FromMinutes(1)),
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

        if (rule.Prefix == null)
        {
            await _next(context);
            return;
        }

        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var allowed = await _rateLimiter.TryAcquireAsync(
            "endpoint", $"{clientIp}|{rule.Prefix}", rule.MaxRequests, rule.Window, context.RequestAborted);

        if (!allowed)
        {
            _logger.LogWarning("Rate limit exceeded for {Path} from {Ip}", path, clientIp);
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers["Retry-After"] = "60";
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync("{\"message\":\"Too many requests. Please try again later.\"}");
            return;
        }

        await _next(context);
    }
}
