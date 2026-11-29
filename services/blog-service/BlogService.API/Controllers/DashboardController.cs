// File: BlogService.API/Controllers/DashboardController.cs
// layer:    API / Controllers
// purpose:  Author dashboard overview (S26) — aggregate stats for the caller.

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

    public DashboardController(IAuthContext auth, AppDbContext db)
    {
        _auth = auth;
        _db = db;
    }

    /// <summary>Aggregate dashboard stats for the authenticated user.</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var uid = _auth.Current.UserId;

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
            .Select(h => new { h.PostId, h.LastReadAt, h.ReadCount })
            .ToListAsync(ct);

        return Ok(new
        {
            posts = posts ?? new { Total = 0, Drafts = 0, Scheduled = 0, Published = 0, Views = 0L, Likes = 0, Comments = 0 },
            engagement,
            recentReads,
        });
    }
}
