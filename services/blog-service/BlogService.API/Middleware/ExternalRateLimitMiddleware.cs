// File: BlogService.API/Middleware/ExternalRateLimitMiddleware.cs
// layer:    API / Middleware
// purpose:  S30 — tiered rate limiting for /api/v1/external/* after API-key auth.
//           Emits 429 envelope + Retry-After + X-RateLimit-* headers.

using BlogService.API.Security;
using BlogService.Infrastructure.Services;

namespace BlogService.API.Middleware;

public sealed class ExternalRateLimitMiddleware
{
    private readonly RequestDelegate _next;

    public ExternalRateLimitMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(
        HttpContext context, IApiKeyContext apiKey, ApiKeyRateLimitService rateLimits)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (!path.StartsWith("/api/v1/external", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        var key = apiKey.Current;
        if (key is null)
        {
            // Not API-key auth — let authorization produce 401/403.
            await _next(context);
            return;
        }

        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var decision = await rateLimits.CheckAsync(
            key, ip, context.Request.Method, path, context.RequestAborted);

        if (decision.Allowed)
        {
            context.Response.Headers["X-RateLimit-Limit"] = decision.Limit.ToString();
            context.Response.Headers["X-RateLimit-Remaining"] = "-1"; // sliding window — exact remaining not tracked
            await _next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.Headers["Retry-After"] = decision.RetryAfterSeconds.ToString();
        context.Response.Headers["X-RateLimit-Limit"] = decision.Limit.ToString();
        context.Response.Headers["X-RateLimit-Remaining"] = "0";
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            error = "rate_limited",
            limit = decision.LimitName,
            retryAfter = decision.RetryAfterSeconds,
        });
    }
}
