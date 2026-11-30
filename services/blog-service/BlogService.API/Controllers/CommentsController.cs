// File: BlogService.API/Controllers/CommentsController.cs
// layer:    API / Controllers
// purpose:  Threaded comments on published posts (S23).

using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers;

public sealed record CommentResponse(
    Guid Id, Guid PostId, Guid? ParentId, string BodyHtml,
    string AuthorUsername, string? AuthorDisplayName, string? AuthorAvatarUrl,
    int LikeCount, bool IsPinned, DateTime? EditedAt,
    DateTime CreatedAt, bool Deleted);

[ApiController]
[Route("api/v1/blog/posts/{postId:guid}/comments")]
[Produces("application/json")]
public sealed class CommentsController : ControllerBase
{
    private readonly CommentService _comments;
    private readonly EngagementService _engagement;
    private readonly AchievementService _achievements;
    private readonly IAuthContext _auth;
    private readonly AppDbContext _db;

    public CommentsController(CommentService comments, EngagementService engagement, AchievementService achievements, IAuthContext auth, AppDbContext db)
    {
        _comments = comments;
        _engagement = engagement;
        _achievements = achievements;
        _auth = auth;
        _db = db;
    }

    private async Task<bool> IsModeratorAsync(Guid userId, CancellationToken ct)
        => _auth.Current.IsAdmin
            || await _db.BlogMembers.AsNoTracking()
                .AnyAsync(m => m.Id == userId && m.IsModerator && m.Status == "active", ct);

    /// <summary>List visible comments (anonymous read).</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid postId, CancellationToken ct)
    {
        var comments = await _comments.ListForPostAsync(postId, ct);
        var authorIds = comments.Select(c => c.AuthorId).Distinct().ToList();
        var members = await _db.BlogMembers.AsNoTracking()
            .Where(m => authorIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);

        var result = comments.Select(c =>
        {
            members.TryGetValue(c.AuthorId, out var a);
            return new CommentResponse(c.Id, c.PostId, c.ParentId, c.BodyHtml,
                a?.Username ?? "unknown", a?.DisplayName, a?.AvatarUrl,
                c.LikeCount, c.IsPinned, c.EditedAt, c.CreatedAt, c.Status == "deleted");
        });
        return Ok(new { items = result });
    }

    /// <summary>Add a comment (authenticated).</summary>
    [HttpPost]
    [Authorize(Policy = "UserOrAdmin")]
    [ProducesResponseType(typeof(CommentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(Guid postId, [FromBody] CreateCommentRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();

        var comment = await _comments.AddAsync(postId, auth.UserId, request.BodyHtml, request.ParentId, ct);
        if (comment is null) return NotFound();

        var member = await _db.BlogMembers.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == auth.UserId, ct);
        await _achievements.EvaluateAsync(auth.UserId, ct);
        return CreatedAtAction(nameof(List), new { postId }, new CommentResponse(
            comment.Id, comment.PostId, comment.ParentId, comment.BodyHtml,
            member?.Username ?? "unknown", member?.DisplayName, member?.AvatarUrl,
            comment.LikeCount, comment.IsPinned, comment.EditedAt, comment.CreatedAt, false));
    }

    /// <summary>Edit own comment body (re-sanitized, sets edited_at).</summary>
    [HttpPut("{commentId:guid}")]
    [Authorize(Policy = "UserOrAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Edit(Guid postId, Guid commentId, [FromBody] EditCommentRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        var ok = await _comments.EditAsync(commentId, auth.UserId, request.BodyHtml, ct);
        return ok ? NoContent() : NotFound();
    }

    /// <summary>Like/dislike a comment (S23).</summary>
    [HttpPut("{commentId:guid}/reaction")]
    [Authorize(Policy = "UserOrAdmin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> React(Guid postId, Guid commentId, [FromBody] CommentReactionRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        var result = await _engagement.ReactCommentAsync(commentId, auth.UserId, request.Type, ct);
        if (result is null)
            return request.Type is "like" or "dislike" ? NotFound() : BadRequest();
        return Ok(new { likeCount = result.Value.Likes, myReaction = result.Value.Mine });
    }

    /// <summary>Pin/unpin a comment — post author, admin, or moderator (S23).</summary>
    [HttpPut("{commentId:guid}/pin")]
    [Authorize(Policy = "UserOrAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Pin(Guid postId, Guid commentId, [FromBody] PinCommentRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        var isMod = await IsModeratorAsync(auth.UserId, ct);
        var ok = await _comments.PinAsync(commentId, auth.UserId, auth.IsAdmin, isMod, request.Pinned, ct);
        return ok ? NoContent() : NotFound();
    }

    /// <summary>Hide a comment — post author, comment author, or admin (S24).</summary>
    [HttpPost("{commentId:guid}/hide")]
    [Authorize(Policy = "UserOrAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Hide(Guid postId, Guid commentId, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        var ok = await _comments.ModerateAsync(commentId, auth.UserId, auth.IsAdmin, hide: true, ct);
        return ok ? NoContent() : NotFound();
    }

    /// <summary>Unhide a comment — same permissions as hide.</summary>
    [HttpPost("{commentId:guid}/unhide")]
    [Authorize(Policy = "UserOrAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unhide(Guid postId, Guid commentId, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        var ok = await _comments.ModerateAsync(commentId, auth.UserId, auth.IsAdmin, hide: false, ct);
        return ok ? NoContent() : NotFound();
    }

    /// <summary>Delete own comment (or admin).</summary>
    [HttpDelete("{commentId:guid}")]
    [Authorize(Policy = "UserOrAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid postId, Guid commentId, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        var ok = await _comments.DeleteAsync(commentId, auth.UserId, auth.IsAdmin, ct);
        return ok ? NoContent() : NotFound();
    }
}

public sealed record CreateCommentRequest(string BodyHtml, Guid? ParentId);
public sealed record EditCommentRequest(string BodyHtml);
public sealed record CommentReactionRequest(string Type);
public sealed record PinCommentRequest(bool Pinned);
