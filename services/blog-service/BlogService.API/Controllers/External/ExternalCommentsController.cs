// File: BlogService.API/Controllers/External/ExternalCommentsController.cs
// layer:    API / Controllers
// purpose:  External comments API — comments on the key owner's posts (S29).

using BlogService.API.Security;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers.External;

[ApiController]
[Route("api/v1/external")]
public sealed class ExternalCommentsController : ExternalControllerBase
{
    private readonly CommentService _comments;
    private readonly AppDbContext _db;

    public ExternalCommentsController(
        IApiKeyContext apiKey, IdempotencyService idempotency,
        CommentService comments, AppDbContext db)
        : base(apiKey, idempotency)
    {
        _comments = comments;
        _db = db;
    }

    /// <summary>List comments on one of the owner's posts.</summary>
    [HttpGet("posts/{postId:guid}/comments")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListForPost(Guid postId, CancellationToken ct)
    {
        if (RequireScope("comments:read") is { } denied) return denied;
        var owns = await _db.Posts.AnyAsync(p => p.Id == postId && p.AuthorId == UserId && !p.IsDeleted, ct);
        if (!owns) return NotFound();
        var items = await _comments.ListForPostAsync(postId, ct);
        return Ok(new
        {
            items = items.Select(c => new
            {
                id = c.Id, postId = c.PostId, parentId = c.ParentId,
                authorId = c.AuthorId, bodyHtml = c.BodyHtml, status = c.Status,
                createdAt = c.CreatedAt,
            })
        });
    }

    /// <summary>Add a comment to one of the owner's posts.</summary>
    [HttpPost("posts/{postId:guid}/comments")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(Guid postId, [FromBody] CreateCommentRequest request, CancellationToken ct)
    {
        if (RequireScope("comments:create") is { } denied) return denied;
        var owns = await _db.Posts.AnyAsync(p => p.Id == postId && p.AuthorId == UserId && !p.IsDeleted, ct);
        if (!owns) return NotFound();

        return await IdempotentAsync(async () =>
        {
            var comment = await _comments.AddAsync(postId, UserId, request.BodyHtml, request.ParentId, ct);
            if (comment is null) return (StatusCodes.Status400BadRequest, (object)new { error = "invalid_comment" });
            return (StatusCodes.Status201Created, (object)new
            {
                id = comment.Id, postId = comment.PostId, parentId = comment.ParentId,
                status = comment.Status, createdAt = comment.CreatedAt,
            });
        }, ct);
    }

    /// <summary>Hide or unhide a comment on an owned post.</summary>
    [HttpPost("comments/{commentId:guid}/moderate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Moderate(Guid commentId, [FromBody] ModerateRequest request, CancellationToken ct)
    {
        if (RequireScope("comments:moderate") is { } denied) return denied;

        return await IdempotentAsync(async () =>
        {
            var ok = await _comments.ModerateAsync(commentId, UserId, false, request.Hide, ct);
            return ok
                ? (StatusCodes.Status204NoContent, (object)new { })
                : (StatusCodes.Status404NotFound, (object)new { error = "not_found" });
        }, ct);
    }

    /// <summary>Delete own comment.</summary>
    [HttpDelete("comments/{commentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid commentId, CancellationToken ct)
    {
        if (RequireScope("comments:moderate") is { } denied) return denied;

        return await IdempotentAsync(async () =>
        {
            var ok = await _comments.DeleteAsync(commentId, UserId, false, ct);
            return ok
                ? (StatusCodes.Status204NoContent, (object)new { })
                : (StatusCodes.Status404NotFound, (object)new { error = "not_found" });
        }, ct);
    }

    public sealed record CreateCommentRequest(string BodyHtml, Guid? ParentId);
    public sealed record ModerateRequest(bool Hide);
}
