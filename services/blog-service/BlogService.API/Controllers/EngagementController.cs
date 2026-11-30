// File: BlogService.API/Controllers/EngagementController.cs
// layer:    API / Controllers
// purpose:  Reactions, bookmarks, follows (S22). Auth required for writes;
//           bookmark/following feeds are owner-only.

using BlogService.API.DTOs;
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
public sealed class EngagementController : ControllerBase
{
    private readonly EngagementService _engagement;
    private readonly AchievementService _achievements;
    private readonly IAuthContext _auth;
    private readonly AppDbContext _db;

    public EngagementController(EngagementService engagement, AchievementService achievements, IAuthContext auth, AppDbContext db)
    {
        _engagement = engagement;
        _achievements = achievements;
        _auth = auth;
        _db = db;
    }

    private Guid UserId => _auth.Current.UserId;

    /// <summary>Set/swap/remove a reaction on a published post: like|dislike|love|helpful|not_helpful.</summary>
    [HttpPut("posts/{postId:guid}/reaction")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> React(Guid postId, [FromBody] ReactionRequest request, CancellationToken ct)
    {
        var result = await _engagement.ReactAsync(postId, UserId, request.Type, ct);
        if (result is null)
            return request.Type is "like" or "dislike" or "love" or "helpful" or "not_helpful"
                ? NotFound() : BadRequest();
        await _achievements.EvaluateAsync(UserId, ct);
        return Ok(new { likeCount = result.Value.Likes, dislikeCount = result.Value.Dislikes, myReaction = result.Value.Mine });
    }

    /// <summary>Remove the caller's reaction.</summary>
    [HttpDelete("posts/{postId:guid}/reaction")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Unreact(Guid postId, CancellationToken ct)
    {
        var existing = await _db.PostReactions.FindAsync([postId, UserId], ct);
        if (existing is null) return Ok(new { likeCount = 0, dislikeCount = 0, myReaction = (string?)null });
        await _engagement.ReactAsync(postId, UserId, existing.Type, ct); // toggles off
        var counts = await _db.Posts.AsNoTracking().Where(p => p.Id == postId)
            .Select(p => new { p.LikeCount, p.DislikeCount }).FirstAsync(ct);
        return Ok(new { likeCount = counts.LikeCount, dislikeCount = counts.DislikeCount, myReaction = (string?)null });
    }

    /// <summary>Toggle bookmark on a published post.</summary>
    [HttpPut("posts/{postId:guid}/bookmark")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Bookmark(Guid postId, CancellationToken ct)
    {
        var state = await _engagement.ToggleBookmarkAsync(postId, UserId, ct);
        if (state is null) return NotFound();
        return Ok(new { bookmarked = state.Value });
    }

    /// <summary>Caller's bookmarked posts.</summary>
    [HttpGet("me/bookmarks")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> MyBookmarks([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var (items, total) = await _engagement.ListBookmarksAsync(UserId, page, pageSize, ct);
        var authorIds = items.Select(p => p.AuthorId).Distinct().ToList();
        var members = await _db.BlogMembers.AsNoTracking().Where(m => authorIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);
        var result = items.Select(p =>
        {
            members.TryGetValue(p.AuthorId, out var a);
            return new PublicPostListItem(p.Id, p.Title, p.Slug, p.Excerpt,
                p.Category?.Name, p.CategoryId, p.WordCount, p.ReadMinutes, p.PublishedAt,
                a?.Username, a?.DisplayName, a?.AvatarUrl);
        });
        return Ok(new { items = result, page, pageSize, total });
    }

    /// <summary>Record a share of a published post (S22/S24).</summary>
    [HttpPost("posts/{postId:guid}/share")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Share(Guid postId, [FromBody] ShareRequest request, CancellationToken ct)
    {
        var ok = await _engagement.SharePostAsync(postId, UserId, request.Platform, ct);
        if (!ok) return NotFound();
        await _achievements.EvaluateAsync(UserId, ct);
        var count = await _db.Posts.AsNoTracking().Where(p => p.Id == postId)
            .Select(p => p.ShareCount).FirstAsync(ct);
        return Ok(new { shareCount = count });
    }

    /// <summary>Toggle follow on a blog member.</summary>
    [HttpPut("authors/{userId:guid}/follow")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Follow(Guid userId, CancellationToken ct)
    {
        var state = await _engagement.ToggleFollowAsync(UserId, userId, ct);
        if (state is null) return userId == UserId ? BadRequest() : NotFound();
        await _achievements.EvaluateAsync(userId, ct);
        return Ok(new { following = state.Value });
    }

    /// <summary>Members who follow the caller.</summary>
    [HttpGet("me/followers")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Followers([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Follows.AsNoTracking().Where(f => f.FolloweeId == UserId);
        var total = await query.CountAsync(ct);
        var followerIds = await query.OrderByDescending(f => f.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(f => f.FollowerId).ToListAsync(ct);
        var members = await _db.BlogMembers.AsNoTracking()
            .Where(m => followerIds.Contains(m.Id))
            .ToListAsync(ct);
        var items = followerIds.Select(id =>
        {
            var m = members.FirstOrDefault(x => x.Id == id);
            return new { id, username = m?.Username, displayName = m?.DisplayName, avatarUrl = m?.AvatarUrl };
        });
        return Ok(new { items, page, pageSize, total });
    }

    /// <summary>Feed of posts from followed authors.</summary>
    [HttpGet("me/following")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> FollowingFeed([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var (items, total) = await _engagement.ListFollowingFeedAsync(UserId, page, pageSize, ct);
        var authorIds = items.Select(p => p.AuthorId).Distinct().ToList();
        var members = await _db.BlogMembers.AsNoTracking().Where(m => authorIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);
        var result = items.Select(p =>
        {
            members.TryGetValue(p.AuthorId, out var a);
            return new PublicPostListItem(p.Id, p.Title, p.Slug, p.Excerpt,
                p.Category?.Name, p.CategoryId, p.WordCount, p.ReadMinutes, p.PublishedAt,
                a?.Username, a?.DisplayName, a?.AvatarUrl);
        });
        return Ok(new { items = result, page, pageSize, total });
    }
}

public sealed record ReactionRequest(string Type);
public sealed record ShareRequest(string Platform);
