// File: BlogService.API/Controllers/CollectionsController.cs
// layer:    API / Controllers
// purpose:  Collections + reading history endpoints (S25).

using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers;

[ApiController]
[Route("api/v1/blog")]
[Authorize(Policy = "UserOrAdmin")]
[Produces("application/json")]
public sealed class CollectionsController : ControllerBase
{
    private readonly CollectionService _collections;
    private readonly AchievementService _achievements;
    private readonly IAuthContext _auth;
    private readonly AppDbContext _db;

    public CollectionsController(CollectionService collections, AchievementService achievements, IAuthContext auth, AppDbContext db)
    {
        _collections = collections;
        _achievements = achievements;
        _auth = auth;
        _db = db;
    }

    private Guid UserId => _auth.Current.UserId;

    [HttpGet("me/collections")]
    public async Task<IActionResult> List(CancellationToken ct)
        => Ok(new { items = await _collections.ListAsync(UserId, ct) });

    [HttpPost("me/collections")]
    public async Task<IActionResult> Create([FromBody] CreateCollectionRequest request, CancellationToken ct)
    {
        var c = await _collections.CreateAsync(UserId, request.Name, request.Description, request.IsPublic, ct);
        return c is null ? BadRequest() : Ok(c);
    }

    [HttpDelete("me/collections/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
        => await _collections.DeleteAsync(id, UserId, _auth.Current.IsAdmin, ct) ? NoContent() : NotFound();

    [HttpPut("me/collections/{id:guid}/posts/{postId:guid}")]
    public async Task<IActionResult> ToggleItem(Guid id, Guid postId, CancellationToken ct)
    {
        var state = await _collections.ToggleItemAsync(id, postId, UserId, ct);
        return state is null ? NotFound() : Ok(new { inCollection = state.Value });
    }

    /// <summary>Public read of a collection (owner or is_public).</summary>
    [HttpGet("collections/{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetItems(Guid id, CancellationToken ct)
    {
        var viewer = _auth.Current.IsAuthenticated ? UserId : (Guid?)null;
        var result = await _collections.ListItemsAsync(id, viewer, ct);
        if (result is null) return NotFound();
        var (items, total) = result.Value;
        var authorIds = items.Select(p => p.AuthorId).Distinct().ToList();
        var members = await _db.BlogMembers.AsNoTracking().Where(m => authorIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);
        var list = items.Select(p =>
        {
            members.TryGetValue(p.AuthorId, out var a);
            return new PublicPostListItem(p.Id, p.Title, p.Slug, p.Excerpt,
                p.Category?.Name, p.CategoryId, p.WordCount, p.ReadMinutes, p.PublishedAt,
                a?.Username, a?.DisplayName, a?.AvatarUrl);
        });
        return Ok(new { items = list, total });
    }

    /// <summary>Record a read of a published post (authenticated).</summary>
    [HttpPost("posts/{postId:guid}/read")]
    public async Task<IActionResult> RecordRead(Guid postId, [FromBody] RecordReadRequest? request, CancellationToken ct)
    {
        var exists = await _db.Posts.AsNoTracking()
            .AnyAsync(p => p.Id == postId && p.Status == PostStatus.Published && !p.IsDeleted, ct);
        if (!exists) return NotFound();
        await _collections.RecordReadAsync(UserId, postId, request?.Progress, ct);
        await _achievements.EvaluateAsync(UserId, ct);
        return NoContent();
    }

    /// <summary>Update reading progress (0-100) for a post (S25).</summary>
    [HttpPut("posts/{postId:guid}/progress")]
    public async Task<IActionResult> UpdateProgress(Guid postId, [FromBody] ProgressRequest request, CancellationToken ct)
    {
        var exists = await _db.Posts.AsNoTracking()
            .AnyAsync(p => p.Id == postId && p.Status == PostStatus.Published && !p.IsDeleted, ct);
        if (!exists) return NotFound();
        await _collections.UpdateProgressAsync(UserId, postId, request.Progress, ct);
        return NoContent();
    }

    /// <summary>Recently read posts for the dashboard.</summary>
    [HttpGet("me/reading-history")]
    public async Task<IActionResult> ReadingHistory([FromQuery] int limit = 20, CancellationToken ct = default)
    {
        var items = await _collections.RecentReadsAsync(UserId, limit, ct);
        var authorIds = items.Select(p => p.AuthorId).Distinct().ToList();
        var members = await _db.BlogMembers.AsNoTracking().Where(m => authorIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);
        var list = items.Select(p =>
        {
            members.TryGetValue(p.AuthorId, out var a);
            return new PublicPostListItem(p.Id, p.Title, p.Slug, p.Excerpt,
                p.Category?.Name, p.CategoryId, p.WordCount, p.ReadMinutes, p.PublishedAt,
                a?.Username, a?.DisplayName, a?.AvatarUrl);
        });
        return Ok(new { items = list });
    }
}

public sealed record CreateCollectionRequest(string Name, string? Description, bool IsPublic);
public sealed record RecordReadRequest(int? Progress);
public sealed record ProgressRequest(int Progress);
