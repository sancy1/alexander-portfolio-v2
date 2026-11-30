// File: AuthService.API/Controllers/UserSettingsController.cs
// Purpose: User-facing settings endpoints — visibility flags, active sessions, UI prefs
// Layer: API

using System.Security.Claims;
using System.Text.Json;
using AuthService.Application.Interfaces.Persistence;
using AuthService.Domain.Entities;
using AuthService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuthService.API.Controllers;

[ApiController]
[Route("api/v1/auth/users")]
[Authorize]
public class UserSettingsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ISocialUserRepository _socialUserRepository;
    private readonly IUnitOfWork _unitOfWork;

    public UserSettingsController(
        AppDbContext db,
        ISocialUserRepository socialUserRepository,
        IUnitOfWork unitOfWork)
    {
        _db = db;
        _socialUserRepository = socialUserRepository;
        _unitOfWork = unitOfWork;
    }

    private Guid GetUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(claim) || !Guid.TryParse(claim, out var id))
            throw new UnauthorizedAccessException("Invalid token");
        return id;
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

        return Ok(new { message = "Session revoked" });
    }

    [HttpPost("sessions/revoke-others")]
    public async Task<IActionResult> RevokeOtherSessions()
    {
        var userId = GetUserId();
        var sessions = await _db.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null)
            .ToListAsync();

        foreach (var s in sessions) s.Revoke();
        await _db.SaveChangesAsync();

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

        var entity = await _db.UserUiPrefs.FindAsync(userId);
        if (entity == null)
        {
            entity = new UserUiPrefs { UserId = userId };
            _db.UserUiPrefs.Add(entity);
        }

        entity.Update(JsonSerializer.Serialize(filtered));
        await _db.SaveChangesAsync();

        return Ok(new { prefs = filtered, updatedAt = entity.UpdatedAt });
    }
}
