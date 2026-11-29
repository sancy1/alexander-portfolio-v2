// File: BlogService.API/Controllers/SettingsController.cs
// layer:    API / Controllers
// purpose:  Blog user settings + achievements (S26).

using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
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

    public SettingsController(IAuthContext auth, AppDbContext db)
    {
        _auth = auth;
        _db = db;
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
        s.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(s);
    }

    /// <summary>Computed achievements from activity stats (S26).</summary>
    [HttpGet("achievements")]
    public async Task<IActionResult> Achievements(CancellationToken ct)
    {
        var uid = UserId;
        var published = await _db.Posts.CountAsync(
            p => p.AuthorId == uid && p.Status == PostStatus.Published && !p.IsDeleted, ct);
        var views = await _db.Posts.Where(p => p.AuthorId == uid && !p.IsDeleted)
            .SumAsync(p => p.ViewCount, ct);
        var followers = await _db.Follows.CountAsync(f => f.FolloweeId == uid, ct);
        var comments = await _db.Comments.CountAsync(c => c.AuthorId == uid && c.Status == "visible", ct);
        var collections = await _db.Collections.CountAsync(c => c.UserId == uid, ct);

        var earned = new List<object>();
        void Award(string id, string name, bool ok) { if (ok) earned.Add(new { id, name }); }

        Award("first-post", "First Post", published >= 1);
        Award("prolific", "Prolific (10 posts)", published >= 10);
        Award("centurion", "Century (100 posts)", published >= 100);
        Award("read-1k", "1K Views", views >= 1000);
        Award("read-10k", "10K Views", views >= 10000);
        Award("influencer", "Influencer (50 followers)", followers >= 50);
        Award("commentator", "Commentator (25 comments)", comments >= 25);
        Award("curator", "Curator (5 collections)", collections >= 5);

        return Ok(new { achievements = earned });
    }
}

public sealed record UpdateSettingsRequest(string? DefaultSort, bool? ShowReadingTime, bool? NewsletterOptIn);
