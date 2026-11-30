// File: AuthService.API/Middleware/RateLimitingMiddleware.cs
// Purpose: In-memory sliding-window rate limiter for sensitive auth endpoints
// Layer: API

using System.Collections.Concurrent;

namespace AuthService.API.Middleware;

public class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RateLimitingMiddleware> _logger;

    // path prefix -> (max requests, window)
    private static readonly (string Prefix, int MaxRequests, TimeSpan Window)[] Rules =
    [
        ("/api/v1/admins/login", 10, TimeSpan.FromMinutes(1)),
        ("/api/v1/admins/register", 5, TimeSpan.FromMinutes(1)),
        ("/api/v1/admins/reset-password", 5, TimeSpan.FromMinutes(1)),
        ("/api/v1/admins/account/restore", 5, TimeSpan.FromMinutes(1)),
        ("/api/v1/auth/google/callback", 20, TimeSpan.FromMinutes(1)),
        ("/api/v1/auth/github/callback", 20, TimeSpan.FromMinutes(1)),
        ("/api/v1/auth/users/complete-registration", 10, TimeSpan.FromMinutes(1)),
        ("/api/v1/auth/users/account/restore", 5, TimeSpan.FromMinutes(1)),
        // 2FA — TOTP brute-force protection (6-digit codes)
        ("/api/v1/auth/2fa/verify-login", 5, TimeSpan.FromMinutes(1)),
        ("/api/v1/auth/users/2fa/verify", 5, TimeSpan.FromMinutes(1)),
        ("/api/v1/auth/users/2fa/setup", 10, TimeSpan.FromMinutes(1)),
        ("/api/v1/auth/users/2fa", 20, TimeSpan.FromMinutes(1)),
        // Integration OAuth callbacks
        ("/api/v1/auth/users/integrations/github/callback", 20, TimeSpan.FromMinutes(1)),
        ("/api/v1/auth/users/integrations/google/callback", 20, TimeSpan.FromMinutes(1)),
        ("/api/outbox/pending", 60, TimeSpan.FromMinutes(1)),
        ("/api/outbox/ack", 60, TimeSpan.FromMinutes(1)),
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
