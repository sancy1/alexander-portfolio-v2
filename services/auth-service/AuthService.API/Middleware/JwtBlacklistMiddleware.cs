using AuthService.Application.Interfaces.Security;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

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

                // Per-session revocation: the session's jti was blacklisted
                // when the user revoked that session in Settings > Security.
                try
                {
                    var jwtForJti = new JwtSecurityTokenHandler().ReadJwtToken(token);
                    var jti = jwtForJti.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Jti)?.Value;
                    if (!string.IsNullOrEmpty(jti) && await tokenBlacklistService.IsJtiBlacklistedAsync(jti))
                    {
                        context.Response.StatusCode = 401;
                        await context.Response.WriteAsJsonAsync(new { message = "Session has been revoked. Please login again." });
                        return;
                    }
                }
                catch
                {
                    // Unparseable token — signature validation downstream will reject it.
                }

                // User-scoped revocation: tokens issued before a password
                // change/reset are dead even if not individually blacklisted.
                var userIdClaim = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userIdClaim) && Guid.TryParse(userIdClaim, out var userId))
                {
                    DateTime? issuedAt = null;
                    try
                    {
                        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
                        issuedAt = jwt.ValidFrom;
                    }
                    catch
                    {
                        // Unparseable token — signature validation downstream will reject it.
                    }

                    if (issuedAt.HasValue && await tokenBlacklistService.IsUserTokenRevokedAsync(userId, issuedAt.Value))
                    {
                        context.Response.StatusCode = 401;
                        await context.Response.WriteAsJsonAsync(new { message = "Token has been revoked. Please login again." });
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                // Redis is down — revocation state is unknown. Fail closed for
                // state-changing and admin requests; fail open only for safe
                // read-only GETs where JWT signature validation still applies.
                _logger.LogError(ex, "Redis blacklist check failed for token.");

                var isSafeRead = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method) || HttpMethods.IsOptions(context.Request.Method);
                var isAdminPath = context.Request.Path.StartsWithSegments("/api/v1/admins") ||
                                  context.Request.Path.StartsWithSegments("/api/v1/admin");

                if (!isSafeRead || isAdminPath)
                {
                    context.Response.StatusCode = 503;
                    await context.Response.WriteAsJsonAsync(new { message = "Authentication service temporarily unavailable. Please retry." });
                    return;
                }
            }
        }

        await _next(context);
    }
}
