using AuthService.Application.Interfaces.Security;

namespace AuthService.API.Middleware;

public class JwtBlacklistMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<JwtBlacklistMiddleware> _logger;

    public JwtBlacklistMiddleware(RequestDelegate next, ILogger<JwtBlacklistMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ITokenBlacklistService tokenBlacklistService)
    {
        // Mirror the JWT extraction priority used by the bearer handler:
        // HttpOnly cookie first, then Authorization: Bearer header.
        var token = context.Request.Cookies["access_token"];

        if (string.IsNullOrEmpty(token))
        {
            var authHeader = context.Request.Headers["Authorization"].ToString();
            if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer "))
            {
                token = authHeader.Substring("Bearer ".Length);
            }
        }

        if (!string.IsNullOrEmpty(token))
        {
            try
            {
                if (await tokenBlacklistService.IsTokenBlacklistedAsync(token))
                {
                    context.Response.StatusCode = 401;
                    await context.Response.WriteAsJsonAsync(new { message = "Token has been revoked. Please login again." });
                    return;
                }
            }
            catch (Exception ex)
            {
                // Redis is down or misconfigured — log it but don't crash the request
                // JWT signature validation still protects the endpoint
                _logger.LogError(ex, "Redis blacklist check failed for token. Allowing request through.");
            }
        }

        await _next(context);
    }
}
