// File: BlogService.API/Controllers/External/ExternalPostsController.cs
// layer:    API / Controllers
// purpose:  External posts API — own posts only, scope-checked, idempotent writes (S29).

using BlogService.API.DTOs;
using BlogService.API.Security;
using BlogService.Domain.Entities;
using BlogService.Domain.Services;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers.External;

[ApiController]
[Route("api/v1/external/posts")]
public sealed class ExternalPostsController : ExternalControllerBase
{
    private readonly PostService _posts;
    private readonly AppDbContext _db;

    public ExternalPostsController(
        IApiKeyContext apiKey, IdempotencyService idempotency,
        PostService posts, AppDbContext db)
        : base(apiKey, idempotency)
    {
        _posts = posts;
        _db = db;
    }

    private static object ToDto(Post p) => new
    {
        id = p.Id, title = p.Title, slug = p.Slug, excerpt = p.Excerpt,
        status = p.Status, categoryId = p.CategoryId, category = p.Category?.Name,
        wordCount = p.WordCount, readMinutes = p.ReadMinutes,
        publishedAt = p.PublishedAt, scheduledAt = p.ScheduledAt,
        createdAt = p.CreatedAt, updatedAt = p.UpdatedAt,
    };

    /// <summary>List the key owner's posts (all statuses).</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List([FromQuery] int limit = 50, CancellationToken ct = default)
    {
        if (RequireScope("posts:read") is { } denied) return denied;
        var items = await _posts.ListByAuthorAsync(UserId, Math.Clamp(limit, 1, 100), ct);
        return Ok(new { items = items.Select(ToDto) });
    }

    /// <summary>Get one of the owner's posts by id.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        if (RequireScope("posts:read") is { } denied) return denied;
        var post = await _posts.GetByIdAsync(id, ct);
        if (post is null || post.AuthorId != UserId) return NotFound();
        return Ok(ToDto(post));
    }

    /// <summary>Create a draft post (Idempotency-Key supported).</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create([FromBody] CreatePostRequest request, CancellationToken ct)
    {
        if (RequireScope("posts:create") is { } denied) return denied;
        if (string.IsNullOrWhiteSpace(request.Title))
            return BadRequest(new { error = "title is required" });

        return await IdempotentAsync(async () =>
        {
            var post = await _posts.CreateDraftAsync(
                UserId, request.Title, request.Excerpt, request.BodyHtml,
                request.BodyMarkdown, request.CategoryId, ct);
            return (StatusCodes.Status201Created, (object)ToDto(post));
        }, ct);
    }

    /// <summary>Update an owned post.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePostRequest request, CancellationToken ct)
    {
        if (RequireScope("posts:update") is { } denied) return denied;

        return await IdempotentAsync(async () =>
        {
            var post = await _posts.UpdateAsync(id, UserId, false,
                request.Title, request.Excerpt, request.BodyHtml, request.BodyMarkdown,
                request.CategoryId, request.MetaTitle, request.MetaDescription, request.FocusKeyword, ct);
            return post is null
                ? (StatusCodes.Status404NotFound, (object)new { error = "not_found" })
                : (StatusCodes.Status200OK, ToDto(post));
        }, ct);
    }

    /// <summary>Soft-delete an owned post.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, [FromQuery] string? reason, CancellationToken ct)
    {
        if (RequireScope("posts:delete") is { } denied) return denied;

        return await IdempotentAsync(async () =>
        {
            var ok = await _posts.SoftDeleteAsync(id, UserId, false, reason, ct);
            return ok
                ? (StatusCodes.Status204NoContent, (object)new { })
                : (StatusCodes.Status404NotFound, (object)new { error = "not_found" });
        }, ct);
    }

    /// <summary>Publish a post (draft/scheduled → published).</summary>
    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Publish(Guid id, CancellationToken ct)
    {
        if (RequireScope("posts:publish") is { } denied) return denied;

        return await IdempotentAsync(async () =>
        {
            try
            {
                var post = await _posts.TransitionAsync(id, UserId, false, PostStatus.Published, null, ct);
                return post is null
                    ? (StatusCodes.Status404NotFound, (object)new { error = "not_found" })
                    : (StatusCodes.Status200OK, ToDto(post));
            }
            catch (InvalidPostTransitionException ex)
            {
                return (StatusCodes.Status400BadRequest, (object)new { error = ex.Message });
            }
        }, ct);
    }

    /// <summary>Schedule a post for future publication.</summary>
    [HttpPost("{id:guid}/schedule")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Schedule(Guid id, [FromBody] ScheduleRequest request, CancellationToken ct)
    {
        if (RequireScope("posts:schedule") is { } denied) return denied;
        if (request.ScheduledAt is null || request.ScheduledAt <= DateTime.UtcNow)
            return BadRequest(new { error = "scheduledAt must be a future UTC time" });

        return await IdempotentAsync(async () =>
        {
            try
            {
                var post = await _posts.TransitionAsync(id, UserId, false, PostStatus.Scheduled, request.ScheduledAt, ct);
                return post is null
                    ? (StatusCodes.Status404NotFound, (object)new { error = "not_found" })
                    : (StatusCodes.Status200OK, ToDto(post));
            }
            catch (InvalidPostTransitionException ex)
            {
                return (StatusCodes.Status400BadRequest, (object)new { error = ex.Message });
            }
        }, ct);
    }

    public sealed record ScheduleRequest(DateTime? ScheduledAt);
}
