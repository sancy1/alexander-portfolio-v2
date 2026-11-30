// File: LandingPageService.API/Middleware/SecurityHeadersMiddleware.cs
// Purpose: Baseline security response headers for all endpoints.
// Layer: API

namespace LandingPageService.API.Middleware;

/// <summary>
/// Adds conservative security headers. API-only service, so
/// default-src 'none' with frame-ancestors 'none' is appropriate.
/// </summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";

        await _next(context);
    }
}
