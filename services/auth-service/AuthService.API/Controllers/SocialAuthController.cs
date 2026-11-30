// File: AuthService.API/Controllers/SocialAuthController.cs
// Purpose: Social authentication endpoints (Google, GitHub)
// Layer: API

using Microsoft.AspNetCore.Mvc;
using MediatR;
using AuthService.Application.Features.Social.Commands;
using AuthService.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using AuthService.Application.DTOs.Requests;
using AuthService.Application.Interfaces.Persistence;
using AuthService.Application.Interfaces.Security;
using AuthService.Application.Interfaces.Services;
using AuthService.Application.Common;
using AuthService.Domain.Entities;
using AuthService.Domain.Interfaces;
using AuthService.Infrastructure.Persistence;
using AuthService.API.Security;
using Microsoft.Extensions.Options;
using OtpNet;

namespace AuthService.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class SocialAuthController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ISocialUserRepository _socialUserRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IWebHostEnvironment _environment;
    private readonly IAdminKeyValidator _adminKeyValidator;
    private readonly ITokenBlacklistService _tokenBlacklistService;
    private readonly JwtSettings _jwtSettings;
    private readonly AppDbContext _db;
    private readonly IJwtGenerator _jwtGenerator;

    private const string AuthCookieName = "access_token";
    private const string OAuthStateCookieName = "oauth_state";

    public SocialAuthController(
        IMediator mediator,
        IHttpClientFactory httpClientFactory,
        ISocialUserRepository socialUserRepository,
        IUnitOfWork unitOfWork,
        IWebHostEnvironment environment,
        IAdminKeyValidator adminKeyValidator,
        ITokenBlacklistService tokenBlacklistService,
        IOptions<JwtSettings> jwtSettings,
        AppDbContext db,
        IJwtGenerator jwtGenerator)
    {
        _mediator = mediator;
        _httpClientFactory = httpClientFactory;
        _socialUserRepository = socialUserRepository;
        _unitOfWork = unitOfWork;
        _environment = environment;
        _adminKeyValidator = adminKeyValidator;
        _tokenBlacklistService = tokenBlacklistService;
        _jwtSettings = jwtSettings.Value;
        _db = db;
        _jwtGenerator = jwtGenerator;
    }

    /// <summary>True when the user has completed TOTP 2FA enrollment.</summary>
    private async Task<bool> IsTwoFactorEnabledAsync(Guid userId)
    {
        var settings = await _db.UserSecuritySettings.FindAsync(userId);
        return settings?.TotpEnabled == true;
    }

    /// <summary>
    /// Second-factor login step. The OAuth callback returns a short-lived
    /// pending token (purpose=2fa_pending, 5 min) when the user has 2FA on;
    /// this endpoint verifies the TOTP code and issues the real session.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("2fa/verify-login")]
    public async Task<IActionResult> VerifyTwoFactorLogin([FromBody] TwoFactorLoginRequest request)
    {
        if (string.IsNullOrEmpty(request.PendingToken) || string.IsNullOrEmpty(request.Code))
        {
            return BadRequest(new { message = "pendingToken and code are required" });
        }

        var userId = _jwtGenerator.ValidateTwoFactorPendingToken(request.PendingToken);
        if (userId == null)
        {
            return Unauthorized(new { message = "Invalid or expired pending token. Please log in again." });
        }

        var settings = await _db.UserSecuritySettings.FindAsync(userId.Value);
        if (settings?.TotpEnabled != true || settings.TotpSecretEncrypted == null)
        {
            return BadRequest(new { message = "2FA is not enabled for this account." });
        }

        string secret;
        try { secret = SecretProtector.Decrypt(settings.TotpSecretEncrypted); }
        catch { return BadRequest(new { message = "Stored secret is corrupt. Contact support." }); }

        var totp = new Totp(Base32Encoding.ToBytes(secret));
        if (!totp.VerifyTotp(request.Code.Replace(" ", ""), out _, new VerificationWindow(previous: 1, future: 1)))
        {
            return BadRequest(new { message = "Invalid authentication code." });
        }

        var user = await _socialUserRepository.GetByIdAsync(userId.Value);
        if (user == null || user.IsDeleted || user.IsAdminBlocked
            || user.Status != AuthService.Domain.Enums.AccountStatus.Active)
        {
            return Unauthorized(new { message = "Account not found or not active." });
        }

        var token = _jwtGenerator.GenerateUserToken(user);
        SetAuthCookie(token);
        await RecordSessionAsync(userId.Value, token);

        return Ok(new
        {
            userId = user.Id,
            email = user.Email,
            displayName = user.DisplayName,
            message = "Login successful"
        });
    }

    public record TwoFactorLoginRequest(string PendingToken, string Code);

    /// <summary>
    /// Records an active session row for the Settings > Security sessions list.
    /// Best-effort: failures are logged but never block login.
    /// </summary>
    private async Task RecordSessionAsync(Guid userId, string? token = null)
    {
        try
        {
            var userAgent = Request.Headers["User-Agent"].ToString();
            _db.UserSessions.Add(new UserSession
            {
                UserId = userId,
                Jti = ExtractJti(token),
                UserAgent = string.IsNullOrEmpty(userAgent) ? null : userAgent[..Math.Min(userAgent.Length, 500)],
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                DeviceLabel = BuildDeviceLabel(userAgent)
            });
            await _db.SaveChangesAsync();
        }
        catch
        {
            // Session tracking is best-effort; never fail a login because of it.
        }
    }

    /// <summary>Reads the jti claim without validating the signature (token was just issued).</summary>
    private static string? ExtractJti(string? token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        try
        {
            var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(token);
            return jwt.Claims.FirstOrDefault(c => c.Type == System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Jti)?.Value;
        }
        catch { return null; }
    }

    private static string? BuildDeviceLabel(string? userAgent)
    {
        if (string.IsNullOrEmpty(userAgent)) return null;
        var os = userAgent.Contains("Windows") ? "Windows"
            : userAgent.Contains("Mac OS") || userAgent.Contains("Macintosh") ? "macOS"
            : userAgent.Contains("Android") ? "Android"
            : userAgent.Contains("iPhone") || userAgent.Contains("iPad") ? "iOS"
            : userAgent.Contains("Linux") ? "Linux" : "Unknown OS";
        var browser = userAgent.Contains("Edg") ? "Edge"
            : userAgent.Contains("Chrome") ? "Chrome"
            : userAgent.Contains("Firefox") ? "Firefox"
            : userAgent.Contains("Safari") ? "Safari" : "Browser";
        return $"{os} · {browser}";
    }

    /// <summary>
    /// Sets the JWT token as an HttpOnly cookie for browser clients.
    /// </summary>
    private void SetAuthCookie(string token)
    {
        Response.Cookies.Append(AuthCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = !_environment.IsDevelopment(),
            SameSite = _environment.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
            Expires = DateTimeOffset.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
            Path = "/",
            IsEssential = true
        });
    }

    /// <summary>
    /// Generates and attaches a secure anti-forgery OAuth state cookie.
    /// </summary>
    private string GenerateAndSetOAuthState()
    {
        var stateBytes = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(stateBytes);
        var state = Convert.ToBase64String(stateBytes);

        Response.Cookies.Append(OAuthStateCookieName, state, new CookieOptions
        {
            HttpOnly = true,
            Secure = !_environment.IsDevelopment(),
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddMinutes(15),
            Path = "/",
            IsEssential = true
        });

        return state;
    }

    /// <summary>
    /// Resolves the OAuth callback URL. In production the URL MUST come from
    /// configuration — deriving it from Request.Host would let an attacker
    /// control redirect_uri via the Host header (auth-code interception).
    /// Returns null when unconfigured in production.
    /// </summary>
    private string? ResolveCallbackUrl(string envVarName, string callbackPath)
    {
        var configured = Environment.GetEnvironmentVariable(envVarName);
        if (!string.IsNullOrEmpty(configured))
        {
            return configured;
        }

        if (_environment.IsProduction())
        {
            return null;
        }

        return $"{Request.Scheme}://{Request.Host}{callbackPath}";
    }

    /// <summary>
    /// Validates the OAuth callback state against the state cookie.
    /// </summary>
    private bool ValidateOAuthState(string? state)
    {
        if (string.IsNullOrEmpty(state)) return false;

        if (!Request.Cookies.TryGetValue(OAuthStateCookieName, out var savedState) || string.IsNullOrEmpty(savedState))
        {
            return false;
        }

        Response.Cookies.Delete(OAuthStateCookieName);
        return string.Equals(state, savedState, StringComparison.Ordinal);
    }

    /// <summary>
    /// Initiate Google OAuth login
    /// </summary>
    [HttpGet("google/login")]
    public IActionResult GoogleLogin()
    {
        var redirectUrl = ResolveCallbackUrl("GOOGLE_CALLBACK_URL", "/api/v1/auth/google/callback");
        if (redirectUrl is null)
        {
            return StatusCode(500, new { error = "OAuth is not configured" });
        }

        var clientId = Environment.GetEnvironmentVariable("GOOGLE_CLIENT_ID");
        var state = GenerateAndSetOAuthState();

        var authUrl = $"https://accounts.google.com/o/oauth2/v2/auth?" +
                    $"client_id={clientId}&" +
                    $"redirect_uri={Uri.EscapeDataString(redirectUrl)}&" +
                    $"response_type=code&" +
                    $"scope=email%20profile&" +
                    $"state={Uri.EscapeDataString(state)}&" +
                    $"access_type=offline";

        return Redirect(authUrl);
    }

    /// <summary>
    /// Google OAuth callback
    /// </summary>
    [HttpGet("google/callback")]
    public async Task<IActionResult> GoogleCallback(string code, string? state = null, string? error = null, string? error_description = null)
    {
        if (!string.IsNullOrEmpty(error))
        {
            return BadRequest(new { message = $"Google error: {error}", description = error_description });
        }

        if (!ValidateOAuthState(state))
        {
            return BadRequest(new { message = "Invalid OAuth state parameter. Potential CSRF request." });
        }

        if (string.IsNullOrEmpty(code))
        {
            return BadRequest(new { message = "Authorization code is missing" });
        }

        var clientId = Environment.GetEnvironmentVariable("GOOGLE_CLIENT_ID");
        var clientSecret = Environment.GetEnvironmentVariable("GOOGLE_CLIENT_SECRET");

        var redirectUrl = ResolveCallbackUrl("GOOGLE_CALLBACK_URL", "/api/v1/auth/google/callback");
        if (redirectUrl is null)
        {
            return BadRequest(new { error = "OAuth is not configured" });
        }

        // Exchange code for access token
        var tokenClient = _httpClientFactory.CreateClient();
        var tokenRequest = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("code", code),
            new KeyValuePair<string, string>("client_id", clientId ?? string.Empty),
            new KeyValuePair<string, string>("client_secret", clientSecret ?? string.Empty),
            new KeyValuePair<string, string>("redirect_uri", redirectUrl),
            new KeyValuePair<string, string>("grant_type", "authorization_code")
        });

        var tokenResponse = await tokenClient.PostAsync("https://oauth2.googleapis.com/token", tokenRequest);
        var tokenResponseBody = await tokenResponse.Content.ReadAsStringAsync();

        if (!tokenResponse.IsSuccessStatusCode)
        {
            return BadRequest(new { message = "Failed to get access token", details = tokenResponseBody });
        }

        var tokenJson = System.Text.Json.JsonSerializer.Deserialize<GoogleTokenResponse>(tokenResponseBody);

        if (tokenJson == null || string.IsNullOrEmpty(tokenJson.AccessToken))
        {
            return BadRequest(new { message = "Failed to parse access token", response = tokenResponseBody });
        }

        // Get user info
        var userClient = _httpClientFactory.CreateClient();
        userClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {tokenJson.AccessToken}");
        var userResponse = await userClient.GetAsync("https://www.googleapis.com/oauth2/v2/userinfo");
        var googleUser = await userResponse.Content.ReadFromJsonAsync<GoogleUserInfo>();

        if (googleUser == null)
        {
            return BadRequest(new { message = "Failed to get user info" });
        }

        if (!googleUser.EmailVerified)
        {
            return BadRequest(new { message = "Google account email is not verified" });
        }

        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        var userAgent = Request.Headers["User-Agent"].ToString() ?? "Unknown";

        var result = await _mediator.Send(new HandleOAuthLoginCommand(
            googleUser.Id,
            SocialProvider.Google,
            googleUser.Email,
            googleUser.Name,
            clientIp,
            userAgent,
            googleUser.Picture
        ));

        if (result.RequiresProfileCompletion)
        {
            return Ok(new
            {
                requiresProfileCompletion = true,
                userId = result.UserId,
                email = googleUser.Email,
                name = googleUser.Name,
                provider = "google",
                registrationToken = result.RegistrationToken
            });
        }

        if (!string.IsNullOrEmpty(result.Token))
        {
            // 2FA gate: if the user has TOTP enabled, don't issue a session yet —
            // return a short-lived pending token for the frontend to complete
            // the second factor via POST /api/v1/auth/2fa/verify-login.
            if (result.UserId.HasValue && await IsTwoFactorEnabledAsync(result.UserId.Value))
            {
                return Ok(new
                {
                    requiresTwoFactor = true,
                    pendingToken = _jwtGenerator.GenerateTwoFactorPendingToken(result.UserId.Value),
                    email = googleUser.Email,
                    displayName = googleUser.Name
                });
            }

            SetAuthCookie(result.Token);
            if (result.UserId.HasValue) await RecordSessionAsync(result.UserId.Value, result.Token);
        }

        return Ok(new
        {
            userId = result.UserId,
            email = googleUser.Email,
            displayName = googleUser.Name,
            message = "Login successful"
        });
    }

    /// <summary>
    /// Initiate GitHub OAuth login
    /// </summary>
    [HttpGet("github/login")]
    public IActionResult GitHubLogin()
    {
        var redirectUrl = ResolveCallbackUrl("GITHUB_CALLBACK_URL", "/api/v1/auth/github/callback");
        if (redirectUrl is null)
        {
            return StatusCode(500, new { error = "OAuth is not configured" });
        }

        var clientId = Environment.GetEnvironmentVariable("GITHUB_CLIENT_ID");
        var state = GenerateAndSetOAuthState();

        var authUrl = $"https://github.com/login/oauth/authorize?" +
                    $"client_id={clientId}&" +
                    $"redirect_uri={Uri.EscapeDataString(redirectUrl)}&" +
                    $"state={Uri.EscapeDataString(state)}&" +
                    $"scope=user:email";

        return Redirect(authUrl);
    }

    /// <summary>
    /// GitHub OAuth callback
    /// </summary>
    [HttpGet("github/callback")]
    public async Task<IActionResult> GitHubCallback(string code, string? state = null)
    {
        if (!ValidateOAuthState(state))
        {
            return BadRequest(new { message = "Invalid OAuth state parameter. Potential CSRF request." });
        }

        if (string.IsNullOrEmpty(code))
        {
            return BadRequest(new { message = "Authorization code is missing" });
        }

        var clientId = Environment.GetEnvironmentVariable("GITHUB_CLIENT_ID");
        var clientSecret = Environment.GetEnvironmentVariable("GITHUB_CLIENT_SECRET");

        var redirectUrl = ResolveCallbackUrl("GITHUB_CALLBACK_URL", "/api/v1/auth/github/callback");
        if (redirectUrl is null)
        {
            return BadRequest(new { error = "OAuth is not configured" });
        }

        // Exchange code for access token via JSON payload request
        var tokenClient = _httpClientFactory.CreateClient();
        var tokenRequest = new HttpRequestMessage(HttpMethod.Post, "https://github.com/login/oauth/access_token")
        {
            Content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("code", code),
                new KeyValuePair<string, string>("client_id", clientId ?? string.Empty),
                new KeyValuePair<string, string>("client_secret", clientSecret ?? string.Empty),
                new KeyValuePair<string, string>("redirect_uri", redirectUrl)
            })
        };
        tokenRequest.Headers.Add("Accept", "application/json");

        var tokenResponse = await tokenClient.SendAsync(tokenRequest);
        if (!tokenResponse.IsSuccessStatusCode)
        {
            return BadRequest(new { message = "Failed to exchange authorization code with GitHub" });
        }

        var tokenJson = await tokenResponse.Content.ReadFromJsonAsync<GitHubTokenResponse>();
        if (tokenJson == null || string.IsNullOrEmpty(tokenJson.AccessToken))
        {
            return BadRequest(new { message = "Failed to parse access token from GitHub response" });
        }

        // Get user info
        var userClient = _httpClientFactory.CreateClient();
        userClient.DefaultRequestHeaders.Add("User-Agent", "AuthService");
        userClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {tokenJson.AccessToken}");
        
        var userResponse = await userClient.GetAsync("https://api.github.com/user");
        var githubUser = await userResponse.Content.ReadFromJsonAsync<GitHubUserInfo>();

        if (githubUser == null)
        {
            return BadRequest(new { message = "Failed to get user info" });
        }

        // Fetch user email details if not present on profile
        var emailResponse = await userClient.GetAsync("https://api.github.com/user/emails");
        var emails = await emailResponse.Content.ReadFromJsonAsync<List<GitHubEmail>>();
        var primaryEmail = emails?.FirstOrDefault(e => e.Primary && e.Verified)?.Email
            ?? emails?.FirstOrDefault(e => e.Verified)?.Email;

        if (string.IsNullOrEmpty(primaryEmail))
        {
            return BadRequest(new { message = "GitHub account has no verified email address" });
        }

        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        var userAgent = Request.Headers["User-Agent"].ToString() ?? "Unknown";

        var result = await _mediator.Send(new HandleOAuthLoginCommand(
            githubUser.Id.ToString(),
            SocialProvider.GitHub,
            primaryEmail,
            githubUser.Name ?? githubUser.Login,
            clientIp,
            userAgent,
            githubUser.AvatarUrl
        ));

        if (result.RequiresProfileCompletion)
        {
            return Ok(new
            {
                requiresProfileCompletion = true,
                userId = result.UserId,
                email = primaryEmail,
                name = githubUser.Name ?? githubUser.Login,
                provider = "github",
                registrationToken = result.RegistrationToken
            });
        }

        if (!string.IsNullOrEmpty(result.Token))
        {
            if (result.UserId.HasValue && await IsTwoFactorEnabledAsync(result.UserId.Value))
            {
                return Ok(new
                {
                    requiresTwoFactor = true,
                    pendingToken = _jwtGenerator.GenerateTwoFactorPendingToken(result.UserId.Value),
                    email = primaryEmail,
                    displayName = githubUser.Name ?? githubUser.Login
                });
            }

            SetAuthCookie(result.Token);
            if (result.UserId.HasValue) await RecordSessionAsync(result.UserId.Value, result.Token);
        }

        return Ok(new
        {
            userId = result.UserId,
            email = primaryEmail,
            displayName = githubUser.Name ?? githubUser.Login,
            message = "Login successful"
        });
    }

    /// <summary>
    /// Log out social user by clearing the HttpOnly auth cookie
    /// </summary>
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        // Blacklist the current token (cookie first, then Bearer header) so it cannot be reused.
        var token = Request.Cookies[AuthCookieName];
        if (string.IsNullOrEmpty(token))
        {
            var authHeader = Request.Headers["Authorization"].ToString();
            if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                token = authHeader.Substring("Bearer ".Length).Trim();
            }
        }

        if (!string.IsNullOrEmpty(token))
        {
            await _tokenBlacklistService.BlacklistTokenAsync(token);
        }

        Response.Cookies.Delete(AuthCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = !_environment.IsDevelopment(),
            SameSite = _environment.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
            Path = "/",
            IsEssential = true
        });

        return Ok(new { message = "Logged out successfully" });
    }

    /// <summary>
    /// Complete user profile after OAuth login (first time only)
    /// </summary>
    [HttpPost("users/complete-registration")]
    public async Task<IActionResult> CompleteRegistration([FromBody] CompleteProfileRequest request)
    {
        if (string.IsNullOrEmpty(request.DisplayName))
        {
            return BadRequest(new { message = "Display name is required" });
        }

        if (string.IsNullOrWhiteSpace(request.RegistrationToken))
        {
            return BadRequest(new { message = "Registration token is required" });
        }

        // The userId is derived from the validated registration token inside the handler.
        // We pass Guid.Empty here; the handler validates the token and uses its bound userId.
        var command = new CompleteUserProfileCommand(Guid.Empty, request.DisplayName, request.AvatarUrl, request.RegistrationToken);
        var result = await _mediator.Send(command);

        if (!result.Success)
        {
            return BadRequest(new { message = result.Message });
        }

        if (!string.IsNullOrEmpty(result.Token))
        {
            SetAuthCookie(result.Token);
        }

        return Ok(new
        {
            userId = result.UserId,
            displayName = request.DisplayName,
            message = "Profile completed successfully"
        });
    }

    /// <summary>
    /// Get social user profile (requires authentication)
    /// </summary>
    [HttpGet("users/profile")]
    [Authorize]
    public async Task<IActionResult> GetProfile()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdClaim))
        {
            return Unauthorized(new { message = "Invalid token" });
        }

        var userId = Guid.Parse(userIdClaim);
        var user = await _socialUserRepository.GetByIdAsync(userId);

        if (user == null)
        {
            return NotFound(new { message = "User not found" });
        }

        return Ok(new
        {
            id = user.Id,
            email = user.Email,
            displayName = user.DisplayName,
            avatarUrl = user.AvatarUrl,
            provider = user.Provider.ToString(),
            isProfileComplete = user.IsProfileComplete,
            createdAt = user.CreatedAt,
            lastLoginAt = user.LastLoginAt,

            fullName = user.FullName,
            jobTitle = user.JobTitle,
            headline = user.Headline,
            tagline = user.Tagline,
            bio = user.Bio,
            phone = user.Phone,
            location = user.Location,
            website = user.Website,
            socialLinks = string.IsNullOrEmpty(user.SocialLinks)
                ? null
                : System.Text.Json.JsonSerializer.Deserialize<object>(user.SocialLinks),
            username = user.Username,
            contactEmail = user.ContactEmail,
            isAvailable = user.IsAvailable,
            publicProfile = user.PublicProfile,
            showActivity = user.ShowActivity
        });
    }

    /// <summary>
    /// Update social user profile (display name only)
    /// </summary>
    [HttpPut("users/profile")]
    [Authorize]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateSocialProfileRequest request)
    {
        if (string.IsNullOrEmpty(request.DisplayName))
        {
            return BadRequest(new { message = "Display name is required" });
        }

        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdClaim))
        {
            return Unauthorized(new { message = "Invalid token" });
        }

        var userId = Guid.Parse(userIdClaim);
        var user = await _socialUserRepository.GetByIdAsync(userId);

        if (user == null)
        {
            return NotFound(new { message = "User not found" });
        }

        user.UpdateProfile(request.DisplayName, user.AvatarUrl);

        _socialUserRepository.Update(user);
        await _unitOfWork.SaveChangesAsync();

        return Ok(new
        {
            message = "Profile updated successfully",
            displayName = user.DisplayName,
            avatarUrl = user.AvatarUrl
        });
    }

    /// <summary>
    /// Update social user public portfolio profile (bio, headline, links, etc.)
    /// </summary>
    [HttpPut("users/public-profile")]
    [Authorize]
    public async Task<IActionResult> UpdatePublicProfile([FromBody] UpdatePublicProfileRequest request)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdClaim))
        {
            return Unauthorized(new { message = "Invalid token" });
        }

        var userId = Guid.Parse(userIdClaim);

        var command = new UpdateSocialPublicProfileCommand(
            userId,
            request.FullName,
            request.JobTitle,
            request.Headline,
            request.Tagline,
            request.Bio,
            request.Phone,
            request.Location,
            request.Website,
            request.SocialLinks,
            request.Username,
            request.ContactEmail,
            request.IsAvailable
        );

        var result = await _mediator.Send(command);

        if (!result.Success)
        {
            return result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)
                ? NotFound(new { message = result.Message })
                : BadRequest(new { message = result.Message });
        }

        return Ok(result);
    }

    /// <summary>
    /// Delete social user account (Soft delete - 30 days reversible OR Hard delete - immediate permanent)
    /// </summary>
    [HttpDelete("users/account")]
    [Authorize]
    public async Task<IActionResult> DeleteSocialUserAccount([FromBody] DeleteSocialUserRequest request)
    {
        if (string.IsNullOrEmpty(request.ConfirmEmail))
        {
            return BadRequest(new { message = "Please enter your email to confirm deletion" });
        }

        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdClaim))
        {
            return Unauthorized(new { message = "Invalid token" });
        }

        var userId = Guid.Parse(userIdClaim);
        var command = new DeleteSocialUserCommand(userId, request.ConfirmEmail, request.PermanentDelete, request.Reason);
        var result = await _mediator.Send(command);

        if (!result.Success)
        {
            return BadRequest(new { message = result.Message });
        }

        Response.Cookies.Delete(AuthCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = !_environment.IsDevelopment(),
            SameSite = _environment.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
            Path = "/",
            IsEssential = true
        });

        return Ok(new
        {
            message = result.Message,
            permanentDeleteDate = result.PermanentDeleteDate,
            isReversible = result.IsReversible
        });
    }

    /// <summary>
    /// Restore a soft-deleted social user account (only works within 30 days)
    /// </summary>
    [HttpPost("users/account/restore")]
    [AllowAnonymous]
    public async Task<IActionResult> RestoreSocialUserAccount([FromBody] RestoreSocialAccountRequest request)
    {
        if (string.IsNullOrEmpty(request.Email))
        {
            return BadRequest(new { message = "Email is required" });
        }

        if (string.IsNullOrEmpty(request.AdminKey) || !_adminKeyValidator.IsValidAdminKey(request.AdminKey))
        {
            return Unauthorized(new { message = "Invalid admin key" });
        }

        var user = await _socialUserRepository.GetByEmailAsync(request.Email);

        if (user == null)
        {
            return NotFound(new { message = "User not found" });
        }

        if (!user.IsDeleted)
        {
            return BadRequest(new { message = "Account is not deleted" });
        }

        if (user.IsAdminBlocked)
        {
            return BadRequest(new { message = "Account is blocked by admin. Cannot self-restore. Contact support." });
        }

        if (user.PermanentDeleteAt <= DateTime.UtcNow)
        {
            return BadRequest(new { message = "Account has been permanently deleted and cannot be restored" });
        }

        user.Restore();
        _socialUserRepository.Update(user);
        await _unitOfWork.SaveChangesAsync();

        return Ok(new { message = "Account restored successfully. You can now login again." });
    }

    /// <summary>
    /// Check social user account deletion status
    /// </summary>
    [HttpGet("users/account/status")]
    [Authorize]
    public async Task<IActionResult> GetSocialUserAccountStatus()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdClaim))
        {
            return Unauthorized(new { message = "Invalid token" });
        }

        var userId = Guid.Parse(userIdClaim);
        var user = await _socialUserRepository.GetByIdAsync(userId);

        if (user == null)
        {
            return NotFound(new { message = "User not found" });
        }

        return Ok(new
        {
            isDeleted = user.IsDeleted,
            deletedAt = user.DeletedAt,
            permanentDeleteAt = user.PermanentDeleteAt,
            canBeRestored = user.IsDeleted && user.PermanentDeleteAt > DateTime.UtcNow,
            deleteReason = user.DeleteReason
        });
    }

    /// <summary>
    /// Upload avatar for social user
    /// </summary>
    [HttpPost("users/avatar")]
    [Authorize]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> UploadSocialUserAvatar([FromForm] IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { message = "No file provided" });
        }

        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdClaim))
        {
            return Unauthorized(new { message = "Invalid token" });
        }

        var userId = Guid.Parse(userIdClaim);
        var command = new UploadSocialUserAvatarCommand(userId, file);

        try
        {
            var result = await _mediator.Send(command);

            if (result == null)
            {
                return NotFound(new { message = "User not found" });
            }

            return Ok(new
            {
                message = "Avatar uploaded successfully",
                avatarUrl = result
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception)
        {
            return StatusCode(500, new { message = "Avatar upload failed" });
        }
    }
}

// Helper models for OAuth serialization
public class GoogleTokenResponse
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("id_token")]
    public string IdToken { get; set; } = string.Empty;

    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }

    [JsonPropertyName("token_type")]
    public string TokenType { get; set; } = string.Empty;

    [JsonPropertyName("scope")]
    public string Scope { get; set; } = string.Empty;
}

public class GoogleUserInfo
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("email_verified")]
    public bool EmailVerified { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("picture")]
    public string Picture { get; set; } = string.Empty;
}

public class GitHubTokenResponse
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("token_type")]
    public string TokenType { get; set; } = string.Empty;

    [JsonPropertyName("scope")]
    public string Scope { get; set; } = string.Empty;
}

public class GitHubUserInfo
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("login")]
    public string Login { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("avatar_url")]
    public string AvatarUrl { get; set; } = string.Empty;
}

public class GitHubEmail
{
    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("primary")]
    public bool Primary { get; set; }

    [JsonPropertyName("verified")]
    public bool Verified { get; set; }
}