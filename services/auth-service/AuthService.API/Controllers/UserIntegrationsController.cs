// File: AuthService.API/Controllers/UserIntegrationsController.cs
// Purpose: Connected third-party app integrations (GitHub, Google) — list, connect, disconnect
// Layer: API

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AuthService.API.Security;
using AuthService.Domain.Entities;
using AuthService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuthService.API.Controllers;

/// <summary>
/// Settings > Integrations. Users connect GitHub/Google accounts; OAuth tokens
/// are stored AES-256-GCM encrypted. State tokens are HMAC-signed so a callback
/// cannot be forged to link an attacker-controlled provider account.
/// </summary>
[ApiController]
[Route("api/v1/auth/users/integrations")]
[Authorize]
public class UserIntegrationsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IWebHostEnvironment _env;

    private static readonly HashSet<string> SupportedProviders = new(StringComparer.OrdinalIgnoreCase)
        { "github", "google" };

    public UserIntegrationsController(
        AppDbContext db,
        IHttpClientFactory httpClientFactory,
        IWebHostEnvironment env)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
        _env = env;
    }

    private Guid GetUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(claim) || !Guid.TryParse(claim, out var id))
            throw new UnauthorizedAccessException("Invalid token");
        return id;
    }

    // =========================================================================
    // LIST / DISCONNECT
    // =========================================================================

    [HttpGet]
    public async Task<IActionResult> ListIntegrations()
    {
        var userId = GetUserId();
        var integrations = await _db.UserIntegrations
            .Where(i => i.UserId == userId && i.Status == "active")
            .OrderBy(i => i.Provider)
            .Select(i => new
            {
                provider = i.Provider,
                username = i.Username,
                avatarUrl = i.AvatarUrl,
                scopes = i.Scopes,
                connectedAt = i.ConnectedAt,
                lastUsedAt = i.LastUsedAt
            })
            .ToListAsync();

        return Ok(new { integrations });
    }

    [HttpDelete("{provider}")]
    public async Task<IActionResult> Disconnect(string provider)
    {
        var userId = GetUserId();
        var integration = await _db.UserIntegrations
            .FirstOrDefaultAsync(i => i.UserId == userId && i.Provider == provider.ToLowerInvariant());

        if (integration == null) return NotFound(new { message = "Integration not found" });

        integration.Revoke();
        await _db.SaveChangesAsync();

        return Ok(new { message = $"{provider} disconnected" });
    }

    // =========================================================================
    // CONNECT (initiate OAuth)
    // =========================================================================

    [HttpPost("{provider}/connect")]
    public IActionResult Connect(string provider)
    {
        provider = provider.ToLowerInvariant();
        if (!SupportedProviders.Contains(provider))
            return BadRequest(new { message = $"Unsupported provider '{provider}'. Supported: github, google." });

        var userId = GetUserId();
        var state = CreateStateToken(userId, provider);
        var redirectUri = ResolveRedirectUri(provider);
        if (redirectUri == null)
            return StatusCode(500, new { error = "OAuth is not configured for this provider" });

        string authUrl = provider switch
        {
            "github" => BuildGitHubAuthUrl(redirectUri, state),
            "google" => BuildGoogleAuthUrl(redirectUri, state),
            _ => throw new InvalidOperationException()
        };

        return Ok(new { authUrl });
    }

    // =========================================================================
    // OAUTH CALLBACKS (provider redirects here; auth cookie is sent on top-level GET)
    // =========================================================================

    // Callbacks are AllowAnonymous: the provider redirect is cross-site so the
    // SameSite=Strict auth cookie is not sent. Security comes from the
    // HMAC-signed state token, which binds the userId and expires in 10 min.
    [AllowAnonymous]
    [HttpGet("github/callback")]
    public async Task<IActionResult> GitHubCallback([FromQuery] string? code, [FromQuery] string? state, [FromQuery] string? error)
    {
        if (!string.IsNullOrEmpty(error))
            return Redirect(SettingsRedirect("error", error));
        if (string.IsNullOrEmpty(code) || !ValidateState(state, "github", out var userId))
            return Redirect(SettingsRedirect("error", "invalid_state"));

        var clientId = Environment.GetEnvironmentVariable("GITHUB_CLIENT_ID");
        var clientSecret = Environment.GetEnvironmentVariable("GITHUB_CLIENT_SECRET");
        var redirectUri = ResolveRedirectUri("github");
        if (redirectUri == null) return Redirect(SettingsRedirect("error", "not_configured"));

        // Exchange code for token
        var tokenClient = _httpClientFactory.CreateClient();
        var tokenResponse = await tokenClient.PostAsync("https://github.com/login/oauth/access_token",
            new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("code", code),
                new KeyValuePair<string, string>("client_id", clientId ?? ""),
                new KeyValuePair<string, string>("client_secret", clientSecret ?? ""),
                new KeyValuePair<string, string>("redirect_uri", redirectUri)
            }));
        tokenResponse.EnsureSuccessStatusCode();
        var tokenBody = await tokenResponse.Content.ReadAsStringAsync();
        var tokenJson = JsonSerializer.Deserialize<GitHubTokenResponse>(tokenBody);
        if (tokenJson?.AccessToken == null)
            return Redirect(SettingsRedirect("error", "token_exchange_failed"));

        // Fetch GitHub user
        var userClient = _httpClientFactory.CreateClient();
        userClient.DefaultRequestHeaders.Add("User-Agent", "AlexanderPortfolio");
        userClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {tokenJson.AccessToken}");
        var userResponse = await userClient.GetAsync("https://api.github.com/user");
        userResponse.EnsureSuccessStatusCode();
        var ghUser = await userResponse.Content.ReadFromJsonAsync<GitHubUserInfo>();
        if (ghUser == null) return Redirect(SettingsRedirect("error", "profile_fetch_failed"));

        await UpsertIntegrationAsync(userId, "github", ghUser.Id.ToString(), ghUser.Login,
            ghUser.AvatarUrl, tokenJson.AccessToken, null, null, "read:user user:email");

        return Redirect(SettingsRedirect("connected", "github"));
    }

    [AllowAnonymous]
    [HttpGet("google/callback")]
    public async Task<IActionResult> GoogleCallback([FromQuery] string? code, [FromQuery] string? state, [FromQuery] string? error)
    {
        if (!string.IsNullOrEmpty(error))
            return Redirect(SettingsRedirect("error", error));
        if (string.IsNullOrEmpty(code) || !ValidateState(state, "google", out var userId))
            return Redirect(SettingsRedirect("error", "invalid_state"));

        var clientId = Environment.GetEnvironmentVariable("GOOGLE_CLIENT_ID");
        var clientSecret = Environment.GetEnvironmentVariable("GOOGLE_CLIENT_SECRET");
        var redirectUri = ResolveRedirectUri("google");
        if (redirectUri == null) return Redirect(SettingsRedirect("error", "not_configured"));

        var tokenClient = _httpClientFactory.CreateClient();
        var tokenResponse = await tokenClient.PostAsync("https://oauth2.googleapis.com/token",
            new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("code", code),
                new KeyValuePair<string, string>("client_id", clientId ?? ""),
                new KeyValuePair<string, string>("client_secret", clientSecret ?? ""),
                new KeyValuePair<string, string>("redirect_uri", redirectUri),
                new KeyValuePair<string, string>("grant_type", "authorization_code")
            }));
        tokenResponse.EnsureSuccessStatusCode();
        var tokenJson = await tokenResponse.Content.ReadFromJsonAsync<GoogleTokenResponse>();
        if (tokenJson?.AccessToken == null)
            return Redirect(SettingsRedirect("error", "token_exchange_failed"));

        var userClient = _httpClientFactory.CreateClient();
        userClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {tokenJson.AccessToken}");
        var userResponse = await userClient.GetAsync("https://www.googleapis.com/oauth2/v2/userinfo");
        userResponse.EnsureSuccessStatusCode();
        var gUser = await userResponse.Content.ReadFromJsonAsync<GoogleUserInfo>();
        if (gUser == null) return Redirect(SettingsRedirect("error", "profile_fetch_failed"));

        await UpsertIntegrationAsync(userId, "google", gUser.Id, gUser.Email,
            gUser.Picture, tokenJson.AccessToken, tokenJson.RefreshToken,
            tokenJson.ExpiresIn.HasValue ? DateTime.UtcNow.AddSeconds(tokenJson.ExpiresIn.Value) : null,
            "email profile");

        return Redirect(SettingsRedirect("connected", "google"));
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private async Task UpsertIntegrationAsync(Guid userId, string provider, string providerUserId,
        string? username, string? avatarUrl, string accessToken,
        string? refreshToken, DateTime? tokenExpiresAt, string scopes)
    {
        var existing = await _db.UserIntegrations
            .FirstOrDefaultAsync(i => i.UserId == userId && i.Provider == provider);

        if (existing == null)
        {
            existing = new UserIntegration { UserId = userId, Provider = provider };
            _db.UserIntegrations.Add(existing);
        }

        existing.ProviderUserId = providerUserId;
        existing.Username = username;
        existing.AvatarUrl = avatarUrl;
        existing.AccessTokenEncrypted = SecretProtector.Encrypt(accessToken);
        // Google only returns refresh_token on first consent — keep the existing
        // one if this response didn't include a new one.
        if (!string.IsNullOrEmpty(refreshToken))
            existing.RefreshTokenEncrypted = SecretProtector.Encrypt(refreshToken);
        existing.TokenExpiresAt = tokenExpiresAt;
        existing.Scopes = scopes;
        existing.Status = "active";
        existing.ConnectedAt = DateTime.UtcNow;
        existing.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
    }

    private string? ResolveRedirectUri(string provider)
    {
        var envVar = provider.ToUpperInvariant() + "_CONNECT_CALLBACK_URL";
        var configured = Environment.GetEnvironmentVariable(envVar);
        if (!string.IsNullOrEmpty(configured)) return configured;

        if (_env.IsProduction()) return null;
        return $"{Request.Scheme}://{Request.Host}/api/v1/auth/users/integrations/{provider}/callback";
    }

    private string SettingsRedirect(string status, string detail)
    {
        var baseUrl = Environment.GetEnvironmentVariable("APP_BASE_URL")?.TrimEnd('/');
        var path = $"/account/settings?integration={status}&provider={Uri.EscapeDataString(detail)}";
        return baseUrl != null ? baseUrl + path : path;
    }

    private string BuildGitHubAuthUrl(string redirectUri, string state)
    {
        var clientId = Environment.GetEnvironmentVariable("GITHUB_CLIENT_ID");
        return $"https://github.com/login/oauth/authorize?" +
               $"client_id={Uri.EscapeDataString(clientId ?? "")}&" +
               $"redirect_uri={Uri.EscapeDataString(redirectUri)}&" +
               $"state={Uri.EscapeDataString(state)}&" +
               $"scope={Uri.EscapeDataString("read:user user:email")}";
    }

    private string BuildGoogleAuthUrl(string redirectUri, string state)
    {
        var clientId = Environment.GetEnvironmentVariable("GOOGLE_CLIENT_ID");
        return $"https://accounts.google.com/o/oauth2/v2/auth?" +
               $"client_id={Uri.EscapeDataString(clientId ?? "")}&" +
               $"redirect_uri={Uri.EscapeDataString(redirectUri)}&" +
               $"response_type=code&" +
               $"scope={Uri.EscapeDataString("email profile")}&" +
               $"state={Uri.EscapeDataString(state)}&" +
               $"access_type=offline";
    }

    // ---- HMAC-signed state token: base64url(json).base64url(hmac) ----

    private string CreateStateToken(Guid userId, string provider)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            uid = userId,
            provider,
            nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16)),
            exp = DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds()
        });
        var payloadB64 = Base64UrlEncode(payload);
        var sig = Base64UrlEncode(ComputeHmac(payloadB64));
        return $"{payloadB64}.{sig}";
    }

    private bool ValidateState(string? state, string expectedProvider, out Guid userId)
    {
        userId = Guid.Empty;
        if (string.IsNullOrEmpty(state)) return false;

        var parts = state.Split('.');
        if (parts.Length != 2) return false;

        var expectedSig = Base64UrlEncode(ComputeHmac(parts[0]));
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(parts[1]), Encoding.ASCII.GetBytes(expectedSig)))
            return false;

        try
        {
            var json = JsonSerializer.Deserialize<StatePayload>(Base64UrlDecode(parts[0]));
            if (json == null || json.Exp < DateTimeOffset.UtcNow.ToUnixTimeSeconds()) return false;
            if (!string.Equals(json.Provider, expectedProvider, StringComparison.OrdinalIgnoreCase)) return false;
            userId = json.Uid;
            return true;
        }
        catch { return false; }
    }

    private byte[] ComputeHmac(string data)
    {
        var key = Environment.GetEnvironmentVariable("JWT_SECRET")
                  ?? Environment.GetEnvironmentVariable("JWT_SECRET_KEY")
                  ?? "dev-only-insecure-secret";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes("integration-state:" + key));
        return hmac.ComputeHash(Encoding.ASCII.GetBytes(data));
    }

    private static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string data)
    {
        var padded = data.Replace('-', '+').Replace('_', '/');
        padded += new string('=', (4 - padded.Length % 4) % 4);
        return Convert.FromBase64String(padded);
    }

    private record StatePayload(Guid Uid, string Provider, string Nonce, long Exp);

    // ---- provider response DTOs ----

    private class GitHubTokenResponse
    {
        [JsonPropertyName("access_token")] public string? AccessToken { get; set; }
    }

    private class GitHubUserInfo
    {
        [JsonPropertyName("id")] public long Id { get; set; }
        [JsonPropertyName("login")] public string? Login { get; set; }
        [JsonPropertyName("avatar_url")] public string? AvatarUrl { get; set; }
    }

    private class GoogleTokenResponse
    {
        [JsonPropertyName("access_token")] public string? AccessToken { get; set; }
        [JsonPropertyName("refresh_token")] public string? RefreshToken { get; set; }
        [JsonPropertyName("expires_in")] public int? ExpiresIn { get; set; }
    }

    private class GoogleUserInfo
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("email")] public string? Email { get; set; }
        [JsonPropertyName("picture")] public string? Picture { get; set; }
    }
}
