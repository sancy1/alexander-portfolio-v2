// File: AuthService.API/Middleware/GatewaySecretMiddleware.cs
namespace AuthService.API.Middleware;

public class GatewaySecretMiddleware
{
    private readonly RequestDelegate _next;
    private readonly string _gatewaySecret;
    private readonly ILogger<GatewaySecretMiddleware> _logger;

    private static readonly string[] BypassPaths =
    [
        "/health",
        "/api/v1/health",
        "/api/outbox/health",
        "/swagger",
        "/swagger/",
        // OAuth provider redirects and inter-service outbox polling cannot carry
        // the gateway secret; they are protected by their own mechanisms
        // (OAuth state cookie / X-Api-Key).
        "/api/v1/auth/google/",
        "/api/v1/auth/github/",
        "/api/outbox"
    ];

    public GatewaySecretMiddleware(
        RequestDelegate next,
        IConfiguration configuration,
        ILogger<GatewaySecretMiddleware> logger)
    {
        _next = next;
        _logger = logger;
        _gatewaySecret = Environment.GetEnvironmentVariable("GATEWAY_SECRET")
            ?? configuration["GATEWAY_SECRET"]
            ?? string.Empty;

        if (string.IsNullOrEmpty(_gatewaySecret))
        {
            // Fail closed in Production: an unconfigured secret must not silently
            // disable the direct-access guard on a public-facing auth service.
            if (Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Production" ||
                configuration["ASPNETCORE_ENVIRONMENT"] == "Production")
            {
                _logger.LogError(
                    "GATEWAY_SECRET is not configured in Production. " +
                    "All non-bypassed requests will be rejected.");
            }
            else
            {
                _logger.LogWarning(
                    "GATEWAY_SECRET is not configured. " +
                    "All requests will be allowed through (non-Production only).");
            }
        }
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Skip check if secret not configured (fail-open only outside Production;
        // in Production an empty secret rejects every non-bypassed request below).
        if (string.IsNullOrEmpty(_gatewaySecret) && !IsProduction())
        {
            await _next(context);
            return;
        }

        // Skip check for all health paths (Render's health checker has no secret)
        var path = context.Request.Path.Value ?? string.Empty;
        if (BypassPaths.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            await _next(context);
            return;
        }

        // Check gateway secret
        var providedSecret = context.Request.Headers["X-Gateway-Secret"].FirstOrDefault();

        if (string.IsNullOrEmpty(providedSecret) ||
            !FixedTimeEquals(providedSecret, _gatewaySecret))
        {
            _logger.LogWarning(
                "Blocked direct access attempt to {Path} from {IP}",
                path,
                context.Connection.RemoteIpAddress);

            context.Response.StatusCode = 403;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"error":"Access denied. Use the API gateway."}""");
            return;
        }

        await _next(context);
    }

    private bool IsProduction()
    {
        var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        return string.Equals(env, "Production", StringComparison.OrdinalIgnoreCase);
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length) return false;
        var diff = 0;
        for (var i = 0; i < a.Length; i++)
        {
            diff |= a[i] ^ b[i];
        }
        return diff == 0;
    }
}