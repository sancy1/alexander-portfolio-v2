// File: BlogService.API/Middleware/RateLimitingMiddleware.cs
// Purpose: In-memory sliding-window rate limiter for sensitive endpoints
// Layer: API

using System.Collections.Concurrent;

namespace BlogService.API.Middleware;

public class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RateLimitingMiddleware> _logger;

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
    ];

    // key = clientIp + pathPrefix, value = queue of request timestamps
    private static readonly ConcurrentDictionary<string, Queue<DateTime>> _hits = new();
    private static readonly object _lock = new();

    public RateLimitingMiddleware(RequestDelegate next, ILogger<RateLimitingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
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
        var key = $"{clientIp}|{rule.Prefix}";
        var now = DateTime.UtcNow;
        var windowStart = now - rule.Window;

        int count;
        lock (_lock)
        {
            if (!_hits.TryGetValue(key, out var queue))
            {
                queue = new Queue<DateTime>();
                _hits[key] = queue;
            }

            while (queue.Count > 0 && queue.Peek() < windowStart)
            {
                queue.Dequeue();
            }

            if (queue.Count >= rule.MaxRequests)
            {
                count = queue.Count;
            }
            else
            {
                queue.Enqueue(now);
                count = queue.Count;
            }
        }

        if (count > rule.MaxRequests)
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
