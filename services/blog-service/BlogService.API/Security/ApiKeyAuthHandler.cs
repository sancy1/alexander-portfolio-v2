// File: BlogService.API/Security/ApiKeyAuthHandler.cs
// layer:    API / Security
// purpose:  X-API-Key authentication scheme for /api/v1/external/* (S28).
//           Personal keys NEVER gain admin privileges — principal is always "user".

using System.Security.Claims;
using System.Text.Encodings.Web;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace BlogService.API.Security;

public sealed class ApiKeyAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "ApiKey";
    public const string HeaderName = "X-API-Key";

    private readonly ApiKeyService _keys;

    public ApiKeyAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ApiKeyService keys)
        : base(options, logger, encoder)
    {
        _keys = keys;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var raw)
            || string.IsNullOrWhiteSpace(raw))
        {
            return AuthenticateResult.NoResult();
        }

        var key = await _keys.AuthenticateAsync(raw.ToString(), Context.RequestAborted);
        if (key is null)
        {
            return AuthenticateResult.Fail("Invalid or expired API key");
        }

        // Optional CIDR allowlist (S29).
        var remoteIp = Context.Connection.RemoteIpAddress;
        if (!ApiKeyService.IpAllowed(key, remoteIp))
        {
            return AuthenticateResult.Fail("Source IP not allowed for this key");
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, key.UserId.ToString()),
            new("sub", key.UserId.ToString()),
            new("type", "user"),          // API keys are never admin, even for admin owners
            new("api_key_id", key.Id.ToString()),
            new("api_key_env", key.Environment),
            new("api_key_tier", key.RateLimitTier),
        };
        foreach (var scope in key.Scopes.Select(s => s.Scope))
        {
            claims.Add(new Claim("scope", scope));
        }

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);

        // Expose the key entity to the request pipeline (scope checks, rate limits).
        Context.Items["ApiKey"] = key;
        return AuthenticateResult.Success(ticket);
    }
}
