// File: BlogService.API/Controllers/CommentSearchController.cs
// layer:    API / Controllers
// purpose:  Cross-post comment search (S20/S23).

using BlogService.Application.Interfaces;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers;

/// <summary>Search visible comments across posts via FTS + trigram (S20).</summary>
[ApiController]
[Route("api/v1/blog/comments")]
[Produces("application/json")]
public sealed class CommentSearchController : ControllerBase
{
    private readonly CommentService _comments;
    private readonly AppDbContext _db;

    public CommentSearchController(CommentService comments, AppDbContext db)
    {
        _comments = comments;
        _db = db;
    }

    /// <summary>Search comments. Optional postId scopes to one post.</summary>
    [HttpGet("search")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Search(
        [FromQuery] string q, [FromQuery] Guid? postId = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _comments.SearchAsync(q ?? string.Empty, postId, page, pageSize, ct);
        if (result is null) return Ok(new { items = Array.Empty<object>(), page, pageSize, total = 0 });

        var (items, total) = result.Value;
        var authorIds = items.Select(c => c.AuthorId).Distinct().ToList();
        var postIds = items.Select(c => c.PostId).Distinct().ToList();
        var members = await _db.BlogMembers.AsNoTracking()
            .Where(m => authorIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);
        var posts = await _db.Posts.AsNoTracking()
            .Where(p => postIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        var list = items.Select(c =>
        {
            members.TryGetValue(c.AuthorId, out var a);
            posts.TryGetValue(c.PostId, out var p);
            return new
            {
                c.Id, c.PostId, postSlug = p?.Slug, postTitle = p?.Title,
                c.ParentId, c.BodyHtml,
                authorUsername = a?.Username, authorDisplayName = a?.DisplayName, authorAvatarUrl = a?.AvatarUrl,
                c.LikeCount, c.IsPinned, c.EditedAt, c.CreatedAt
            };
        });
        return Ok(new { items = list, page, pageSize, total });
    }
}
