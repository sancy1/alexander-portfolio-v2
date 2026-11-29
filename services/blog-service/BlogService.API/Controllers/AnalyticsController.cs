// File: BlogService.API/Controllers/AnalyticsController.cs
// layer:    API / Controllers
// purpose:  Engagement tracking + platform admin stats (S42).

using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers;

public sealed record TrackEventRequest(Guid PostId, string Type, string? Referrer);

[ApiController]
[Route("api/v1/blog")]
[Produces("application/json")]
public sealed class AnalyticsController : ControllerBase
{
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.Ordinal)
    {
        "view", "like", "comment", "share", "bookmark", "follow",
    };

    private readonly IAuthContext _auth;
    private readonly AppDbContext _db;

    public AnalyticsController(IAuthContext auth, AppDbContext db)
    {
        _auth = auth;
        _db = db;
    }

    /// <summary>
    /// POST /api/v1/blog/analytics/track — record an engagement event.
    /// Anonymous for views; authenticated actor id attached when present.
    /// </summary>
    [HttpPost("analytics/track")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Track([FromBody] TrackEventRequest request, CancellationToken ct)
    {
        if (!AllowedTypes.Contains(request.Type))
            return BadRequest(new { error = $"type must be one of: {string.Join(", ", AllowedTypes)}" });

        var post = await _db.Posts.AsNoTracking()
            .Where(p => p.Id == request.PostId && !p.IsDeleted)
            .Select(p => new { p.Id, p.Status })
            .FirstOrDefaultAsync(ct);
        if (post is null || post.Status != PostStatus.Published)
            return NotFound();

        var auth = _auth.Current;
        _db.AnalyticsEvents.Add(new AnalyticsEvent
        {
            Id = Guid.NewGuid(),
            PostId = request.PostId,
            EventType = request.Type,
            ActorId = auth.IsAuthenticated ? auth.UserId : null,
            Referrer = request.Referrer is { Length: > 500 } ? request.Referrer[..500] : request.Referrer,
            CreatedAt = DateTime.UtcNow,
        });

        // Maintain denormalised counters atomically (fixed SQL per type — no interpolation).
        switch (request.Type)
        {
            case "view":
                await _db.Database.ExecuteSqlRawAsync(
                    "UPDATE blog.posts SET view_count = view_count + 1, updated_at = now() WHERE id = {0}",
                    request.PostId);
                break;
            case "like":
                await _db.Database.ExecuteSqlRawAsync(
                    "UPDATE blog.posts SET like_count = like_count + 1, updated_at = now() WHERE id = {0}",
                    request.PostId);
                break;
            case "comment":
                await _db.Database.ExecuteSqlRawAsync(
                    "UPDATE blog.posts SET comment_count = comment_count + 1, updated_at = now() WHERE id = {0}",
                    request.PostId);
                break;
            case "share":
                await _db.Database.ExecuteSqlRawAsync(
                    "UPDATE blog.posts SET share_count = share_count + 1, updated_at = now() WHERE id = {0}",
                    request.PostId);
                break;
            case "bookmark":
                await _db.Database.ExecuteSqlRawAsync(
                    "UPDATE blog.posts SET bookmark_count = bookmark_count + 1, updated_at = now() WHERE id = {0}",
                    request.PostId);
                break;
        }
        await _db.SaveChangesAsync(ct);
        return Accepted();
    }

    /// <summary>
    /// GET /api/v1/blog/admin/stats — platform-wide stats for operators (S42).
    /// </summary>
    [HttpGet("admin/stats")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> AdminStats([FromQuery] int days = 30, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 365);
        var since = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-days));

        var totals = await _db.Posts.AsNoTracking()
            .Where(p => !p.IsDeleted)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Published = g.Count(p => p.Status == PostStatus.Published),
                Drafts = g.Count(p => p.Status == PostStatus.Draft),
                Scheduled = g.Count(p => p.Status == PostStatus.Scheduled),
                Views = g.Sum(p => p.ViewCount),
                Authors = g.Select(p => p.AuthorId).Distinct().Count(),
            })
            .FirstOrDefaultAsync(ct);

        var eventsByType = await _db.AnalyticsEvents.AsNoTracking()
            .Where(e => e.CreatedAt >= since.ToDateTime(TimeOnly.MinValue))
            .GroupBy(e => e.EventType)
            .Select(g => new { Type = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var topPosts = await _db.PostStatsDaily.AsNoTracking()
            .Where(s => s.Date >= since)
            .GroupBy(s => s.PostId)
            .Select(g => new { PostId = g.Key, Views = g.Sum(s => s.Views) })
            .OrderByDescending(x => x.Views)
            .Take(10)
            .ToListAsync(ct);

        var topPostIds = topPosts.Select(t => t.PostId).ToList();
        var topPostTitles = await _db.Posts.AsNoTracking()
            .Where(p => topPostIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Title, p.Slug })
            .ToListAsync(ct);
        var titleMap = topPostTitles.ToDictionary(t => t.Id, t => new { t.Title, t.Slug });

        return Ok(new
        {
            windowDays = days,
            totals,
            eventsByType,
            topPosts = topPosts.Select(t => new
            {
                postId = t.PostId,
                title = titleMap.TryGetValue(t.PostId, out var tm) ? tm.Title : null,
                slug = titleMap.TryGetValue(t.PostId, out var tm2) ? tm2.Slug : null,
                views = t.Views,
            }),
        });
    }
}
