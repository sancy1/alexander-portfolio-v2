// File: BlogService.API/Controllers/DashboardController.cs
// layer:    API / Controllers
// purpose:  Author dashboard overview + lists, analytics, activity, streak,
//           AI-usage proxy (S25/S26/S27 completion).

using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers;

[ApiController]
[Route("api/v1/blog/me/dashboard")]
[Authorize(Policy = "UserOrAdmin")]
[Produces("application/json")]
public sealed class DashboardController : ControllerBase
{
    private readonly IAuthContext _auth;
    private readonly AppDbContext _db;
    private readonly IHttpClientFactory _httpFactory;

    public DashboardController(IAuthContext auth, AppDbContext db, IHttpClientFactory httpFactory)
    {
        _auth = auth;
        _db = db;
        _httpFactory = httpFactory;
    }

    private Guid UserId => _auth.Current.UserId;

    /// <summary>Aggregate dashboard stats for the authenticated user.</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var uid = UserId;

        var posts = await _db.Posts.AsNoTracking()
            .Where(p => p.AuthorId == uid && !p.IsDeleted)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Drafts = g.Count(p => p.Status == PostStatus.Draft),
                Scheduled = g.Count(p => p.Status == PostStatus.Scheduled),
                Published = g.Count(p => p.Status == PostStatus.Published),
                Views = g.Sum(p => p.ViewCount),
                Likes = g.Sum(p => p.LikeCount),
                Comments = g.Sum(p => p.CommentCount),
            })
            .FirstOrDefaultAsync(ct);

        var engagement = new
        {
            Followers = await _db.Follows.CountAsync(f => f.FolloweeId == uid, ct),
            Following = await _db.Follows.CountAsync(f => f.FollowerId == uid, ct),
            Bookmarks = await _db.Bookmarks.CountAsync(b => b.UserId == uid, ct),
            Collections = await _db.Collections.CountAsync(c => c.UserId == uid, ct),
        };

        var recentReads = await _db.ReadingHistory.AsNoTracking()
            .Where(h => h.UserId == uid)
            .OrderByDescending(h => h.LastReadAt)
            .Take(5)
            .Select(h => new { h.PostId, h.LastReadAt, h.ReadCount, h.Progress })
            .ToListAsync(ct);

        return Ok(new
        {
            posts = posts ?? new { Total = 0, Drafts = 0, Scheduled = 0, Published = 0, Views = 0L, Likes = 0, Comments = 0 },
            engagement,
            recentReads,
        });
    }

    // ---- dashboard lists (S26) ----

    /// <summary>Posts saved to the caller's collections.</summary>
    [HttpGet("saved")]
    public async Task<IActionResult> Saved([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.Status == PostStatus.Published && !p.IsDeleted
                && _db.CollectionItems.Any(i => i.PostId == p.Id
                    && _db.Collections.Any(c => c.Id == i.CollectionId && c.UserId == UserId)));
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.PublishedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new { items = await MapPostsAsync(items, ct), page, pageSize, total });
    }

    /// <summary>Posts the caller liked or loved.</summary>
    [HttpGet("liked")]
    public async Task<IActionResult> Liked([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.Status == PostStatus.Published && !p.IsDeleted
                && _db.PostReactions.Any(r => r.PostId == p.Id && r.UserId == UserId
                    && (r.Type == "like" || r.Type == "love")));
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.PublishedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new { items = await MapPostsAsync(items, ct), page, pageSize, total });
    }

    /// <summary>Posts the caller shared.</summary>
    [HttpGet("shared")]
    public async Task<IActionResult> Shared([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.Status == PostStatus.Published && !p.IsDeleted
                && _db.Shares.Any(s => s.PostId == p.Id && s.UserId == UserId));
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.PublishedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new { items = await MapPostsAsync(items, ct), page, pageSize, total });
    }

    /// <summary>The caller's own comments.</summary>
    [HttpGet("comments")]
    public async Task<IActionResult> MyComments([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Comments.AsNoTracking()
            .Where(c => c.AuthorId == UserId && c.Status != "deleted");
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(c => c.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var postIds = items.Select(c => c.PostId).Distinct().ToList();
        var posts = await _db.Posts.AsNoTracking()
            .Where(p => postIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);
        var list = items.Select(c => new
        {
            c.Id, c.PostId,
            postSlug = posts.TryGetValue(c.PostId, out var p) ? p.Slug : null,
            postTitle = posts.TryGetValue(c.PostId, out var p2) ? p2.Title : null,
            c.BodyHtml, c.LikeCount, c.IsPinned, c.CreatedAt, c.EditedAt
        });
        return Ok(new { items = list, page, pageSize, total });
    }

    /// <summary>The caller's published posts.</summary>
    [HttpGet("posts")]
    public async Task<IActionResult> MyPosts([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.AuthorId == UserId && p.Status == PostStatus.Published && !p.IsDeleted);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.PublishedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new { items = await MapPostsAsync(items, ct), page, pageSize, total });
    }

    /// <summary>The caller's drafts.</summary>
    [HttpGet("drafts")]
    public async Task<IActionResult> MyDrafts([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.AuthorId == UserId && p.Status == PostStatus.Draft && !p.IsDeleted);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new { items = await MapPostsAsync(items, ct), page, pageSize, total });
    }

    /// <summary>Members the caller follows.</summary>
    [HttpGet("following")]
    public async Task<IActionResult> Following([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Follows.AsNoTracking().Where(f => f.FollowerId == UserId);
        var total = await query.CountAsync(ct);
        var ids = await query.OrderByDescending(f => f.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(f => f.FolloweeId).ToListAsync(ct);
        var members = await _db.BlogMembers.AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .Select(m => new { m.Id, m.Username, m.DisplayName, m.AvatarUrl, m.Bio })
            .ToListAsync(ct);
        return Ok(new { items = members, page, pageSize, total });
    }

    // ---- analytics + activity (S27) ----

    /// <summary>Aggregate analytics for the caller's posts (post_stats_daily + events).</summary>
    [HttpGet("analytics")]
    public async Task<IActionResult> Analytics([FromQuery] int days = 30, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 365);
        var since = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-days));
        var uid = UserId;

        var postIds = _db.Posts.AsNoTracking()
            .Where(p => p.AuthorId == uid && !p.IsDeleted)
            .Select(p => p.Id);

        var daily = await _db.PostStatsDaily.AsNoTracking()
            .Where(s => postIds.Contains(s.PostId) && s.Date >= since)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Views = g.Sum(s => s.Views),
                Likes = g.Sum(s => s.Likes),
                Comments = g.Sum(s => s.Comments),
                Shares = g.Sum(s => s.Shares),
                Bookmarks = g.Sum(s => s.Bookmarks),
            })
            .FirstOrDefaultAsync(ct);

        var byType = await _db.AnalyticsEvents.AsNoTracking()
            .Where(e => e.PostId != null && postIds.Contains(e.PostId.Value)
                && e.CreatedAt >= DateTime.UtcNow.AddDays(-days))
            .GroupBy(e => e.EventType)
            .Select(g => new { type = g.Key, count = g.Count() })
            .ToListAsync(ct);

        var topReferrers = await _db.AnalyticsEvents.AsNoTracking()
            .Where(e => e.PostId != null && postIds.Contains(e.PostId.Value)
                && e.Referrer != null && e.CreatedAt >= DateTime.UtcNow.AddDays(-days))
            .GroupBy(e => e.Referrer!)
            .OrderByDescending(g => g.Count())
            .Take(10)
            .Select(g => new { referrer = g.Key, count = g.Count() })
            .ToListAsync(ct);

        return Ok(new
        {
            days,
            totals = daily ?? new { Views = 0L, Likes = 0L, Comments = 0L, Shares = 0L, Bookmarks = 0L },
            byType,
            topReferrers,
        });
    }

    /// <summary>Recent activity feed: analytics events on own posts + own comments.</summary>
    [HttpGet("activity")]
    public async Task<IActionResult> Activity([FromQuery] int limit = 30, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 100);
        var uid = UserId;
        var postIds = _db.Posts.AsNoTracking()
            .Where(p => p.AuthorId == uid && !p.IsDeleted)
            .Select(p => p.Id);

        var events = await _db.AnalyticsEvents.AsNoTracking()
            .Where(e => e.PostId != null && postIds.Contains(e.PostId.Value))
            .OrderByDescending(e => e.CreatedAt)
            .Take(limit)
            .Select(e => new { type = e.EventType, e.PostId, e.ActorId, e.Referrer, e.CreatedAt })
            .ToListAsync(ct);

        var comments = await _db.Comments.AsNoTracking()
            .Where(c => c.AuthorId == uid && c.Status != "deleted")
            .OrderByDescending(c => c.CreatedAt)
            .Take(limit)
            .Select(c => new { type = "comment", c.Id, c.PostId, c.CreatedAt, ActorId = (Guid?)null, Referrer = (string?)null })
            .ToListAsync(ct);

        var merged = events.Cast<object>().Concat(comments.Cast<object>())
            .OrderByDescending(x => (DateTime)x.GetType().GetProperty("CreatedAt")!.GetValue(x)!)
            .Take(limit)
            .ToList();

        return Ok(new { items = merged });
    }

    /// <summary>Reading streak: consecutive days (UTC) with at least one read.</summary>
    [HttpGet("reading-streak")]
    public async Task<IActionResult> ReadingStreak(CancellationToken ct)
    {
        var dates = await _db.ReadingHistory.AsNoTracking()
            .Where(h => h.UserId == UserId)
            .Select(h => h.LastReadAt.Date)
            .Distinct()
            .OrderByDescending(d => d)
            .ToListAsync(ct);

        var streak = 0;
        var today = DateTime.UtcNow.Date;
        var expected = dates.Count > 0 && dates[0] == today ? today : today.AddDays(-1);
        foreach (var d in dates)
        {
            if (d == expected) { streak++; expected = expected.AddDays(-1); }
            else if (d < expected) break;
        }
        return Ok(new { streak, lastReadDate = dates.FirstOrDefault() });
    }

    /// <summary>Proxy to the AI service usage endpoint (S27).</summary>
    [HttpGet("ai-usage")]
    public async Task<IActionResult> AiUsage(CancellationToken ct)
    {
        var client = _httpFactory.CreateClient("ai-studio");
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/ai/usage");
        var auth = Request.Headers.Authorization.ToString();
        if (!string.IsNullOrEmpty(auth)) request.Headers.TryAddWithoutValidation("Authorization", auth);
        var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return new ContentResult
        {
            StatusCode = (int)response.StatusCode,
            Content = body,
            ContentType = response.Content.Headers.ContentType?.ToString() ?? "application/json"
        };
    }

    private async Task<IReadOnlyList<object>> MapPostsAsync(List<Post> posts, CancellationToken ct)
    {
        var authorIds = posts.Select(p => p.AuthorId).Distinct().ToList();
        var members = await _db.BlogMembers.AsNoTracking()
            .Where(m => authorIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);
        return posts.Select(p =>
        {
            members.TryGetValue(p.AuthorId, out var a);
            return (object)new
            {
                p.Id, p.Title, p.Slug, p.Excerpt,
                categoryName = p.Category?.Name, p.CategoryId,
                p.WordCount, p.ReadMinutes, p.PublishedAt, p.Status, p.Origin,
                p.ViewCount, p.LikeCount, p.CommentCount, p.ShareCount, p.BookmarkCount,
                authorUsername = a?.Username, authorDisplayName = a?.DisplayName, authorAvatarUrl = a?.AvatarUrl
            };
        }).ToList();
    }
}
