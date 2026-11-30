// File: BlogService.API/Controllers/SettingsController.cs
// layer:    API / Controllers
// purpose:  Blog user settings + achievements (S26).

using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers;

[ApiController]
[Route("api/v1/blog/me")]
[Authorize(Policy = "UserOrAdmin")]
[Produces("application/json")]
public sealed class SettingsController : ControllerBase
{
    private readonly IAuthContext _auth;
    private readonly AppDbContext _db;
    private readonly AchievementService _achievements;

    public SettingsController(IAuthContext auth, AppDbContext db, AchievementService achievements)
    {
        _auth = auth;
        _db = db;
        _achievements = achievements;
    }

    private Guid UserId => _auth.Current.UserId;

    /// <summary>Get blog settings (defaults when unset).</summary>
    [HttpGet("settings")]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var s = await _db.UserSettings.AsNoTracking()
            .FirstOrDefaultAsync(x => x.UserId == UserId, ct);
        return Ok(s ?? new UserSettings { UserId = UserId });
    }

    /// <summary>Upsert blog settings.</summary>
    [HttpPut("settings")]
    public async Task<IActionResult> Update([FromBody] UpdateSettingsRequest request, CancellationToken ct)
    {
        var s = await _db.UserSettings.FirstOrDefaultAsync(x => x.UserId == UserId, ct);
        if (s is null)
        {
            s = new UserSettings { UserId = UserId };
            _db.UserSettings.Add(s);
        }
        if (request.DefaultSort is not null) s.DefaultSort = request.DefaultSort;
        if (request.ShowReadingTime is not null) s.ShowReadingTime = request.ShowReadingTime.Value;
        if (request.NewsletterOptIn is not null) s.NewsletterOptIn = request.NewsletterOptIn.Value;
        if (request.HideAnalytics is not null) s.HideAnalytics = request.HideAnalytics.Value;
        s.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(s);
    }

    /// <summary>All achievements with earned flags (S26).</summary>
    [HttpGet("achievements")]
    public async Task<IActionResult> Achievements(CancellationToken ct)
    {
        var items = await _achievements.ListForUserAsync(UserId, ct);
        return Ok(new { achievements = items });
    }
}

public sealed record UpdateSettingsRequest(
    string? DefaultSort, bool? ShowReadingTime, bool? NewsletterOptIn, bool? HideAnalytics);
