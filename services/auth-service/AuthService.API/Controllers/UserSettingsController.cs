// File: AuthService.API/Controllers/UserSettingsController.cs
// Purpose: User-facing settings endpoints — visibility flags, active sessions, UI prefs
// Layer: API

using System.Security.Claims;
using System.Text.Json;
using AuthService.API.Security;
using AuthService.Application.Interfaces.Persistence;
using AuthService.Application.Interfaces.Security;
using AuthService.Domain.Entities;
using AuthService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OtpNet;
using QRCoder;

namespace AuthService.API.Controllers;

[ApiController]
[Route("api/v1/auth/users")]
[Authorize]
public class UserSettingsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ISocialUserRepository _socialUserRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITokenBlacklistService _tokenBlacklist;

    public UserSettingsController(
        AppDbContext db,
        ISocialUserRepository socialUserRepository,
        IUnitOfWork unitOfWork,
        ITokenBlacklistService tokenBlacklist)
    {
        _db = db;
        _socialUserRepository = socialUserRepository;
        _unitOfWork = unitOfWork;
        _tokenBlacklist = tokenBlacklist;
    }

    private Guid GetUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(claim) || !Guid.TryParse(claim, out var id))
            throw new UnauthorizedAccessException("Invalid token");
        return id;
    }

    /// <summary>Reads the jti claim from the caller's bearer token (cookie or header).</summary>
    private string? ExtractJtiFromRequest()
    {
        var token = Request.Cookies["access_token"];
        if (string.IsNullOrEmpty(token))
        {
            var auth = Request.Headers["Authorization"].ToString();
            if (auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                token = auth["Bearer ".Length..].Trim();
        }
        if (string.IsNullOrEmpty(token)) return null;
        try
        {
            var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(token);
            return jwt.Claims.FirstOrDefault(c => c.Type == System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Jti)?.Value;
        }
        catch { return null; }
    }

    // =========================================================================
    // VISIBILITY (Settings > Profile > Visibility card)
    // =========================================================================

    public record VisibilityResponse(bool PublicProfile, bool ShowActivity);
    public record VisibilityRequest(bool? PublicProfile, bool? ShowActivity);

    [HttpGet("visibility")]
    public async Task<IActionResult> GetVisibility()
    {
        var userId = GetUserId();
        var user = await _socialUserRepository.GetByIdAsync(userId);
        if (user == null) return NotFound(new { message = "User not found" });

        return Ok(new VisibilityResponse(user.PublicProfile, user.ShowActivity));
    }

    [HttpPut("visibility")]
    public async Task<IActionResult> UpdateVisibility([FromBody] VisibilityRequest request)
    {
        var userId = GetUserId();
        var user = await _socialUserRepository.GetByIdAsync(userId);
        if (user == null) return NotFound(new { message = "User not found" });

        user.UpdateVisibility(request.PublicProfile, request.ShowActivity);
        _socialUserRepository.Update(user);
        await _unitOfWork.SaveChangesAsync();

        return Ok(new VisibilityResponse(user.PublicProfile, user.ShowActivity));
    }

    // =========================================================================
    // ACTIVE SESSIONS (Settings > Security > Active sessions)
    // =========================================================================

    [HttpGet("sessions")]
    public async Task<IActionResult> GetSessions()
    {
        var userId = GetUserId();
        var sessions = await _db.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null)
            .OrderByDescending(s => s.LastSeenAt)
            .Select(s => new
            {
                id = s.Id,
                deviceLabel = s.DeviceLabel,
                userAgent = s.UserAgent,
                ipAddress = s.IpAddress,
                createdAt = s.CreatedAt,
                lastSeenAt = s.LastSeenAt
            })
            .ToListAsync();

        return Ok(new { sessions });
    }

    [HttpDelete("sessions/{id:guid}")]
    public async Task<IActionResult> RevokeSession(Guid id)
    {
        var userId = GetUserId();
        var session = await _db.UserSessions
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId);

        if (session == null) return NotFound(new { message = "Session not found" });

        session.Revoke();
        await _db.SaveChangesAsync();

        // Kill the actual token: blacklist its jti so the JWT dies immediately
        // instead of living until natural expiry.
        if (!string.IsNullOrEmpty(session.Jti))
            await _tokenBlacklist.BlacklistJtiAsync(session.Jti);

        return Ok(new { message = "Session revoked" });
    }

    [HttpPost("sessions/revoke-others")]
    public async Task<IActionResult> RevokeOtherSessions()
    {
        var userId = GetUserId();

        // Identify the caller's own session so we don't revoke it.
        var currentJti = ExtractJtiFromRequest();
        var sessions = await _db.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null
                        && (currentJti == null || s.Jti != currentJti))
            .ToListAsync();

        foreach (var s in sessions) s.Revoke();
        await _db.SaveChangesAsync();

        foreach (var s in sessions.Where(s => !string.IsNullOrEmpty(s.Jti)))
            await _tokenBlacklist.BlacklistJtiAsync(s.Jti!);

        return Ok(new { message = $"Revoked {sessions.Count} session(s)" });
    }

    // =========================================================================
    // UI PREFS (Settings > Appearance; theme, locale, density, etc.)
    // =========================================================================

    [HttpGet("ui-prefs")]
    public async Task<IActionResult> GetUiPrefs()
    {
        var userId = GetUserId();
        var prefs = await _db.UserUiPrefs.FindAsync(userId);

        if (prefs == null)
            return Ok(new { prefs = new Dictionary<string, JsonElement>() });

        var dict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(prefs.Prefs)
                   ?? new Dictionary<string, JsonElement>();
        return Ok(new { prefs = dict, updatedAt = prefs.UpdatedAt });
    }

    [HttpPut("ui-prefs")]
    public async Task<IActionResult> UpdateUiPrefs([FromBody] Dictionary<string, JsonElement> prefs)
    {
        var userId = GetUserId();

        // Whitelist known UI pref keys to prevent arbitrary blob growth
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "theme", "accentColor", "density", "fontSize", "reduceMotion",
            "locale", "timezone", "dateFormat", "keyboardShortcuts"
        };
        var filtered = prefs.Where(kv => allowed.Contains(kv.Key))
                            .ToDictionary(kv => kv.Key, kv => kv.Value);

        // Cap total serialized size — prefs are a UI blob, not a data store.
        var serialized = JsonSerializer.Serialize(filtered);
        if (serialized.Length > 8192)
            return BadRequest(new { message = "Preferences payload too large (max 8 KB)." });

        var entity = await _db.UserUiPrefs.FindAsync(userId);
        if (entity == null)
        {
            entity = new UserUiPrefs { UserId = userId };
            _db.UserUiPrefs.Add(entity);
        }

        entity.Update(serialized);
        await _db.SaveChangesAsync();

        return Ok(new { prefs = filtered, updatedAt = entity.UpdatedAt });
    }

    // =========================================================================
    // TWO-FACTOR AUTHENTICATION (Settings > Security > 2FA)
    // =========================================================================

    private const string TotpIssuer = "AlexanderPortfolio";

    [HttpGet("2fa")]
    public async Task<IActionResult> GetTwoFactor()
    {
        var userId = GetUserId();
        var settings = await _db.UserSecuritySettings.FindAsync(userId);

        return Ok(new
        {
            enabled = settings?.TotpEnabled ?? false,
            enrolledAt = settings?.TotpEnabledAt
        });
    }

    public record TotpVerifyRequest(string Code);

    [HttpPost("2fa/setup")]
    public async Task<IActionResult> SetupTwoFactor()
    {
        var userId = GetUserId();
        var user = await _socialUserRepository.GetByIdAsync(userId);
        if (user == null) return NotFound(new { message = "User not found" });

        var existing = await _db.UserSecuritySettings.FindAsync(userId);
        if (existing?.TotpEnabled == true)
            return BadRequest(new { message = "2FA is already enabled. Disable it first to re-enroll." });

        // Generate a new secret and store it encrypted (pending until verified)
        var key = KeyGeneration.GenerateRandomKey(20);
        var base32Secret = Base32Encoding.ToString(key);
        var encrypted = SecretProtector.Encrypt(base32Secret);

        if (existing == null)
        {
            existing = new UserSecuritySettings { UserId = userId };
            _db.UserSecuritySettings.Add(existing);
        }
        existing.SetPendingSecret(encrypted);
        await _db.SaveChangesAsync();

        var otpUri = $"otpauth://totp/{TotpIssuer}:{Uri.EscapeDataString(user.Email)}?secret={base32Secret}&issuer={TotpIssuer}&digits=6&period=30";

        // QR code as PNG data URL for the frontend to render
        string qrDataUrl;
        using (var qrGenerator = new QRCodeGenerator())
        using (var qrData = qrGenerator.CreateQrCode(otpUri, QRCodeGenerator.ECCLevel.Q))
        using (var qrCode = new PngByteQRCode(qrData))
        {
            var pngBytes = qrCode.GetGraphic(6);
            qrDataUrl = "data:image/png;base64," + Convert.ToBase64String(pngBytes);
        }

        return Ok(new
        {
            secret = base32Secret,   // shown for manual entry fallback
            otpauthUri = otpUri,
            qrCodeDataUrl = qrDataUrl,
            message = "Scan the QR code with your authenticator app, then verify with a code."
        });
    }

    [HttpPost("2fa/verify")]
    public async Task<IActionResult> VerifyTwoFactor([FromBody] TotpVerifyRequest request)
    {
        var userId = GetUserId();
        var settings = await _db.UserSecuritySettings.FindAsync(userId);
        if (settings?.TotpSecretEncrypted == null)
            return BadRequest(new { message = "No pending 2FA setup. Call /2fa/setup first." });

        string secret;
        try { secret = SecretProtector.Decrypt(settings.TotpSecretEncrypted); }
        catch { return BadRequest(new { message = "Stored secret is corrupt. Restart setup." }); }

        var totp = new Totp(Base32Encoding.ToBytes(secret));
        if (!totp.VerifyTotp(request.Code?.Replace(" ", ""), out _, new VerificationWindow(previous: 1, future: 1)))
            return BadRequest(new { message = "Invalid code. Check your authenticator app and try again." });

        settings.EnableTotp();
        await _db.SaveChangesAsync();

        return Ok(new { enabled = true, enrolledAt = settings.TotpEnabledAt });
    }

    [HttpDelete("2fa")]
    public async Task<IActionResult> DisableTwoFactor([FromBody] TotpVerifyRequest request)
    {
        var userId = GetUserId();
        var settings = await _db.UserSecuritySettings.FindAsync(userId);
        if (settings?.TotpEnabled != true || settings.TotpSecretEncrypted == null)
            return BadRequest(new { message = "2FA is not enabled." });

        // Require a valid current code to disable — prevents session-hijack disable
        string secret;
        try { secret = SecretProtector.Decrypt(settings.TotpSecretEncrypted); }
        catch { return BadRequest(new { message = "Stored secret is corrupt." }); }

        var totp = new Totp(Base32Encoding.ToBytes(secret));
        if (!totp.VerifyTotp(request.Code?.Replace(" ", ""), out _, new VerificationWindow(previous: 1, future: 1)))
            return BadRequest(new { message = "Invalid code. Enter a current code from your authenticator app." });

        settings.DisableTotp();
        await _db.SaveChangesAsync();

        return Ok(new { enabled = false });
    }

    // =========================================================================
    // GDPR DATA EXPORT (Settings > Danger Zone > Export data)
    // =========================================================================

    [HttpGet("export")]
    public async Task<IActionResult> ExportData()
    {
        var userId = GetUserId();
        var user = await _socialUserRepository.GetByIdAsync(userId);
        if (user == null) return NotFound(new { message = "User not found" });

        var sessions = await _db.UserSessions
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.LastSeenAt)
            .Select(s => new
            {
                deviceLabel = s.DeviceLabel,
                ipAddress = s.IpAddress,
                createdAt = s.CreatedAt,
                lastSeenAt = s.LastSeenAt,
                revokedAt = s.RevokedAt
            })
            .ToListAsync();

        var uiPrefs = await _db.UserUiPrefs.FindAsync(userId);
        var security = await _db.UserSecuritySettings.FindAsync(userId);

        var export = new
        {
            exportedAt = DateTime.UtcNow,
            profile = new
            {
                id = user.Id,
                email = user.Email,
                displayName = user.DisplayName,
                avatarUrl = user.AvatarUrl,
                provider = user.Provider.ToString(),
                fullName = user.FullName,
                jobTitle = user.JobTitle,
                headline = user.Headline,
                tagline = user.Tagline,
                bio = user.Bio,
                phone = user.Phone,
                location = user.Location,
                website = user.Website,
                socialLinks = user.SocialLinks,
                username = user.Username,
                contactEmail = user.ContactEmail,
                isAvailable = user.IsAvailable,
                publicProfile = user.PublicProfile,
                showActivity = user.ShowActivity,
                createdAt = user.CreatedAt,
                lastLoginAt = user.LastLoginAt
            },
            sessions,
            uiPrefs = uiPrefs == null ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(uiPrefs.Prefs),
            security = new
            {
                twoFactorEnabled = security?.TotpEnabled ?? false,
                twoFactorEnabledAt = security?.TotpEnabledAt
            },
            note = "Data from other services (notifications, AI settings, blog, records) must be exported via their own APIs."
        };

        var json = JsonSerializer.Serialize(export, new JsonSerializerOptions { WriteIndented = true });
        return File(
            System.Text.Encoding.UTF8.GetBytes(json),
            "application/json",
            $"account-export-{userId}.json");
    }
}
