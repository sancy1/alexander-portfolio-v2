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
    DateTime CreatedAt, bool Deleted);

[ApiController]
[Route("api/v1/blog/posts/{postId:guid}/comments")]
[Produces("application/json")]
public sealed class CommentsController : ControllerBase
{
    private readonly CommentService _comments;
    private readonly IAuthContext _auth;
    private readonly AppDbContext _db;

    public CommentsController(CommentService comments, IAuthContext auth, AppDbContext db)
    {
        _comments = comments;
        _auth = auth;
        _db = db;
    }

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
                c.CreatedAt, c.Status == "deleted");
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
        return CreatedAtAction(nameof(List), new { postId }, new CommentResponse(
            comment.Id, comment.PostId, comment.ParentId, comment.BodyHtml,
            member?.Username ?? "unknown", member?.DisplayName, member?.AvatarUrl,
            comment.CreatedAt, false));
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
