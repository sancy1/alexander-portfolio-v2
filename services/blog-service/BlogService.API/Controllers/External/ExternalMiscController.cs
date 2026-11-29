// File: BlogService.API/Controllers/External/ExternalMiscController.cs
// layer:    API / Controllers
// purpose:  External taxonomy, profile, and analytics reads (S29).

using BlogService.API.Security;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers.External;

/// <summary>Categories and tags — read-only reference data for external clients.</summary>
[ApiController]
[Route("api/v1/external")]
public sealed class ExternalTaxonomyController : ExternalControllerBase
{
    private readonly AppDbContext _db;

    public ExternalTaxonomyController(IApiKeyContext apiKey, IdempotencyService idempotency, AppDbContext db)
        : base(apiKey, idempotency) => _db = db;

    [HttpGet("categories")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Categories(CancellationToken ct)
    {
        if (RequireScope("posts:read") is { } denied) return denied;
        var items = await _db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new { id = c.Id, name = c.Name, slug = c.Slug, postCount = c.PostCount })
            .ToListAsync(ct);
        return Ok(new { items });
    }

    [HttpGet("tags")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Tags([FromQuery] string? q, CancellationToken ct)
    {
        if (RequireScope("posts:read") is { } denied) return denied;
        var query = _db.Tags.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(t => t.NormalizedName.Contains(term));
        }
        var items = await query.OrderByDescending(t => t.PostCount).Take(100)
            .Select(t => new { id = t.Id, name = t.Name, postCount = t.PostCount })
            .ToListAsync(ct);
        return Ok(new { items });
    }
}

/// <summary>Key owner's public profile + own analytics.</summary>
[ApiController]
[Route("api/v1/external")]
public sealed class ExternalProfileController : ExternalControllerBase
{
    private readonly AppDbContext _db;

    public ExternalProfileController(IApiKeyContext apiKey, IdempotencyService idempotency, AppDbContext db)
        : base(apiKey, idempotency) => _db = db;

    /// <summary>Public profile of the key owner.</summary>
    [HttpGet("profile")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Profile(CancellationToken ct)
    {
        if (RequireScope("profile:read") is { } denied) return denied;
        var member = await _db.BlogMembers.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == UserId, ct);
        if (member is null) return NotFound();
        return Ok(new
        {
            id = member.Id, username = member.Username, displayName = member.DisplayName,
            avatarUrl = member.AvatarUrl, bio = member.Bio,
        });
    }

    /// <summary>Aggregate stats for the key owner's posts.</summary>
    [HttpGet("analytics")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Analytics(CancellationToken ct)
    {
        if (RequireScope("analytics:read") is { } denied) return denied;
        var stats = await _db.Posts.AsNoTracking()
            .Where(p => p.AuthorId == UserId && !p.IsDeleted)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                totalPosts = g.Count(),
                published = g.Count(p => p.Status == PostStatus.Published),
                drafts = g.Count(p => p.Status == PostStatus.Draft),
                scheduled = g.Count(p => p.Status == PostStatus.Scheduled),
                totalViews = g.Sum(p => p.ViewCount),
                totalLikes = g.Sum(p => p.LikeCount),
                totalComments = g.Sum(p => p.CommentCount),
            })
            .FirstOrDefaultAsync(ct);
        return Ok(stats ?? new
        {
            totalPosts = 0, published = 0, drafts = 0, scheduled = 0,
            totalViews = 0L, totalLikes = 0, totalComments = 0,
        });
    }
}
