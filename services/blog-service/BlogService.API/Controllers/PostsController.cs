// File: BlogService.API/Controllers/PostsController.cs
// layer:    API / Controllers
// purpose:  Draft CRUD + status transitions for blog posts (S07).
//           Owner-only writes; author id always comes from the JWT, never the body.

using BlogService.API.DTOs;
using BlogService.Application.Interfaces;
using BlogService.Domain.Entities;
using BlogService.Domain.Services;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers;

/// <summary>Public post list item — no body content.</summary>
public sealed record PublicPostListItem(
    Guid Id, string Title, string Slug, string? Excerpt,
    string? CategoryName, Guid? CategoryId,
    int WordCount, int ReadMinutes,
    DateTime? PublishedAt, string? AuthorUsername, string? AuthorDisplayName, string? AuthorAvatarUrl);

/// <summary>Public article detail — full sanitized body + author + TOC.</summary>
public sealed record PublicPostDetail(
    Guid Id, string Title, string Slug, string? Excerpt,
    string BodyHtml, string? BodyMarkdown,
    string? CategoryName, Guid? CategoryId,
    string? MetaTitle, string? MetaDescription, string? FocusKeyword,
    int WordCount, int ReadMinutes,
    long ViewCount, int LikeCount, int DislikeCount, int CommentCount, int ShareCount, int BookmarkCount,
    DateTime? PublishedAt,
    PublicAuthor Author,
    IReadOnlyList<PostService.HeadingItem> Toc);

/// <summary>Public author card.</summary>
public sealed record PublicAuthor(
    Guid Id, string? Username, string? DisplayName, string? AvatarUrl, string? Bio);

/// <summary>
/// Post management endpoints. All writes require an authenticated user
/// (UserOrAdmin policy); ownership is enforced in PostService against
/// IAuthContext.UserId — admins may act on any post.
/// </summary>
[ApiController]
[Route("api/v1/blog/posts")]
[Authorize(Policy = "UserOrAdmin")]
[Produces("application/json")]
public sealed class PostsController : ControllerBase
{
    private readonly PostService _posts;
    private readonly IAuthContext _auth;
    private readonly ISecurityEventLogger _securityLog;
    private readonly BlogService.Infrastructure.Persistence.AppDbContext _db;
    private readonly ILogger<PostsController> _logger;

    public PostsController(
        PostService posts,
        IAuthContext auth,
        ISecurityEventLogger securityLog,
        BlogService.Infrastructure.Persistence.AppDbContext db,
        ILogger<PostsController> logger)
    {
        _posts = posts;
        _auth = auth;
        _securityLog = securityLog;
        _db = db;
        _logger = logger;
    }

    /// <summary>Create a draft post.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreatePostRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();

        try
        {
            var post = await _posts.CreateDraftAsync(
                auth.UserId, request.Title, request.Excerpt, request.BodyHtml,
                request.BodyMarkdown, request.CategoryId, ct);
            return CreatedAtAction(nameof(GetById), new { id = post.Id }, ToResponse(post));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create post for user {UserId}", auth.UserId);
            return StatusCode(500, new { error = "Failed to create post" });
        }
    }

    /// <summary>Public feed: published posts only, paginated (S09). Anonymous.</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListPublished(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? categoryId = null,
        [FromQuery] Guid? tagId = null,
        [FromQuery] string? q = null,
        [FromQuery] string sort = "newest",
        CancellationToken ct = default)
    {
        var (items, total) = await _posts.ListPublishedAsync(page, pageSize, categoryId, tagId, q, sort, ct);

        // Author display fields for list cards — one batched lookup.
        var authorIds = items.Select(p => p.AuthorId).Distinct().ToList();
        var members = await _db.BlogMembers.AsNoTracking()
            .Where(m => authorIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);

        var result = items.Select(p =>
        {
            members.TryGetValue(p.AuthorId, out var author);
            return new PublicPostListItem(
                p.Id, p.Title, p.Slug, p.Excerpt,
                p.Category?.Name, p.CategoryId,
                p.WordCount, p.ReadMinutes,
                p.PublishedAt,
                author?.Username, author?.DisplayName, author?.AvatarUrl);
        });

        return Ok(new { items = result, page, pageSize, total });
    }

    /// <summary>Public article by slug — published only (S09). Anonymous.</summary>
    [HttpGet("{slug}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PublicPostDetail), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBySlug(string slug, CancellationToken ct)
    {
        var result = await _posts.GetPublishedBySlugAsync(slug, ct);
        if (result is null) return NotFound();

        var (post, author, toc) = result.Value;
        return Ok(new PublicPostDetail(
            post.Id, post.Title, post.Slug, post.Excerpt,
            post.BodyHtml, post.BodyMarkdown,
            post.Category?.Name, post.CategoryId,
            post.MetaTitle, post.MetaDescription, post.FocusKeyword,
            post.WordCount, post.ReadMinutes,
            post.ViewCount, post.LikeCount, post.DislikeCount, post.CommentCount, post.ShareCount, post.BookmarkCount,
            post.PublishedAt,
            new PublicAuthor(author?.Id ?? post.AuthorId, author?.Username, author?.DisplayName, author?.AvatarUrl, author?.Bio),
            toc));
    }

    /// <summary>Related published posts for an article (S21). Anonymous.</summary>
    [HttpGet("{id:guid}/related")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRelated(Guid id, [FromQuery] int limit = 5, CancellationToken ct = default)
    {
        var related = await _posts.GetRelatedAsync(id, limit, ct);
        var authorIds = related.Select(p => p.AuthorId).Distinct().ToList();
        var members = await _db.BlogMembers.AsNoTracking()
            .Where(m => authorIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);
        var items = related.Select(p =>
        {
            members.TryGetValue(p.AuthorId, out var author);
            return new PublicPostListItem(
                p.Id, p.Title, p.Slug, p.Excerpt,
                p.Category?.Name, p.CategoryId,
                p.WordCount, p.ReadMinutes, p.PublishedAt,
                author?.Username, author?.DisplayName, author?.AvatarUrl);
        });
        return Ok(new { items });
    }

    /// <summary>Public author profile + published posts (S21). Anonymous.</summary>
    [HttpGet("authors/{username}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAuthor(
        string username, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var (member, items, total) = await _posts.ListByAuthorUsernameAsync(username, page, pageSize, ct);
        if (member is null) return NotFound();

        var result = items.Select(p => new PublicPostListItem(
            p.Id, p.Title, p.Slug, p.Excerpt,
            p.Category?.Name, p.CategoryId,
            p.WordCount, p.ReadMinutes, p.PublishedAt,
            member.Username, member.DisplayName, member.AvatarUrl));

        return Ok(new
        {
            author = new PublicAuthor(member.Id, member.Username, member.DisplayName, member.AvatarUrl, member.Bio),
            items = result, page, pageSize, total
        });
    }

    /// <summary>List the caller's own posts (all statuses, non-deleted).</summary>
    [HttpGet("mine")]
    [ProducesResponseType(typeof(IEnumerable<PostResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMine([FromQuery] int limit = 50, CancellationToken ct = default)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();

        var posts = await _posts.ListByAuthorAsync(auth.UserId, limit, ct);
        return Ok(posts.Select(ToResponse));
    }

    /// <summary>Get a single post by id (owner or admin; public reads arrive in S09).</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var auth = _auth.Current;
        var post = await _posts.GetByIdAsync(id, ct);
        if (post is null) return NotFound();

        // Drafts/scheduled/archived are owner-only until S09 adds public reads.
        if (post.Status != PostStatus.Published
            && post.AuthorId != auth.UserId
            && !auth.IsAdmin)
        {
            _securityLog.LogAccessDenied(auth.UserId, auth.DisplayName, "post_not_public", $"/api/v1/blog/posts/{id}");
            return NotFound(); // 404 not 403 — do not leak existence
        }

        return Ok(ToResponse(post));
    }

    /// <summary>Update editable fields of an owned post.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePostRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();

        try
        {
            var post = await _posts.UpdateAsync(
                id, auth.UserId, auth.IsAdmin,
                request.Title, request.Excerpt, request.BodyHtml, request.BodyMarkdown,
                request.CategoryId, request.MetaTitle, request.MetaDescription, request.FocusKeyword, ct);

            if (post is null)
            {
                _securityLog.LogAccessDenied(auth.UserId, auth.DisplayName, "post_update_denied", $"/api/v1/blog/posts/{id}");
                return NotFound();
            }
            return Ok(ToResponse(post));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update post {PostId}", id);
            return StatusCode(500, new { error = "Failed to update post" });
        }
    }

    /// <summary>Soft-delete an owned post.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, [FromQuery] string? reason, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();

        var deleted = await _posts.SoftDeleteAsync(id, auth.UserId, auth.IsAdmin, reason, ct);
        if (!deleted)
        {
            _securityLog.LogAccessDenied(auth.UserId, auth.DisplayName, "post_delete_denied", $"/api/v1/blog/posts/{id}");
            return NotFound();
        }
        return NoContent();
    }

    /// <summary>Transition post status (draft→scheduled→published→archived, etc.).</summary>
    [HttpPost("{id:guid}/status")]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Transition(Guid id, [FromBody] TransitionPostRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();

        try
        {
            var post = await _posts.TransitionAsync(id, auth.UserId, auth.IsAdmin, request.Status, request.ScheduledAt, ct);
            if (post is null)
            {
                _securityLog.LogAccessDenied(auth.UserId, auth.DisplayName, "post_transition_denied", $"/api/v1/blog/posts/{id}");
                return NotFound();
            }
            return Ok(ToResponse(post));
        }
        catch (InvalidPostTransitionException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>List version snapshots for a post (owner/admin).</summary>
    [HttpGet("{id:guid}/versions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListVersions(Guid id, CancellationToken ct)
    {
        var auth = _auth.Current;
        var post = await _posts.GetByIdAsync(id, ct);
        if (post is null) return NotFound();
        if (post.AuthorId != auth.UserId && !auth.IsAdmin)
        {
            _securityLog.LogAccessDenied(auth.UserId, auth.DisplayName, "post_versions_denied", $"/api/v1/blog/posts/{id}/versions");
            return NotFound();
        }

        var versions = await _posts.ListVersionsAsync(id, ct);
        return Ok(versions.Select(v => new
        {
            v.Id, v.VersionNumber, v.Title, v.Excerpt, v.Actor, v.ChangeSummary, v.JobId, v.CreatedAt
        }));
    }

    /// <summary>Restore a post's content from a version snapshot (owner/admin).</summary>
    [HttpPost("{id:guid}/versions/{versionNumber:int}/restore")]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RestoreVersion(Guid id, int versionNumber, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();

        var post = await _posts.RestoreVersionAsync(id, versionNumber, auth.UserId, auth.IsAdmin, ct);
        if (post is null)
        {
            _securityLog.LogAccessDenied(auth.UserId, auth.DisplayName, "post_restore_denied", $"/api/v1/blog/posts/{id}/versions/{versionNumber}");
            return NotFound();
        }
        return Ok(ToResponse(post));
    }

    private static PostResponse ToResponse(Post p) => new(
        p.Id, p.AuthorId, p.Title, p.Slug, p.Excerpt, p.Status, p.Origin,
        p.CategoryId, p.Category?.Name, p.WordCount, p.ReadMinutes, p.Featured,
        p.PublishedAt, p.ScheduledAt, p.CreatedAt, p.UpdatedAt);
}
