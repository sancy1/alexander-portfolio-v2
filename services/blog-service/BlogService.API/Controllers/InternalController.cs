// File: BlogService.API/Controllers/InternalController.cs
// layer:    API / Controllers
// purpose:  Service-to-service endpoints for AI Studio (S10).
//           Auth: X-Api-Key bound to the ai-studio consumer identity (per-consumer
//           keys from P4) or the legacy shared key during migration.
//           Restricted to /internal/v1/* — never exposed on public routes.
// spec:     BLOG_AI_IMPLEMENTATION_PLAN.md S10; v2.1 Appendix B draft payload.

using System.Text.Json;
using BlogService.Application.Interfaces;
using BlogService.Application.Interfaces.Messaging;
using BlogService.Domain.Entities;
using BlogService.Domain.Services;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Resilience;
using BlogService.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlogService.API.Controllers;

/// <summary>
/// Internal API consumed by ai-studio. Every endpoint requires a valid
/// inter-service API key; bound identities must be "ai-studio" (the legacy
/// shared key is accepted during migration).
/// </summary>
[ApiController]
[Route("internal/v1")]
[Produces("application/json")]
public sealed class InternalController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly PostService _posts;
    private readonly MediaService _media;
    private readonly IContentSanitizer _sanitizer;
    private readonly IOutboxEmitter _outbox;
    private readonly IConfiguration _configuration;
    private readonly ILogger<InternalController> _logger;

    public InternalController(
        AppDbContext db,
        PostService posts,
        MediaService media,
        IContentSanitizer sanitizer,
        IOutboxEmitter outbox,
        IConfiguration configuration,
        ILogger<InternalController> logger)
    {
        _db = db;
        _posts = posts;
        _media = media;
        _sanitizer = sanitizer;
        _outbox = outbox;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Authenticate the caller. Returns the bound consumer identity, or null
    /// when the key is missing/invalid/not ai-studio.
    /// </summary>
    private string? AuthenticateCaller()
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var extracted))
        {
            return null;
        }

        var legacyKey = Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY")
            ?? _configuration["InterService:ApiKey"];

        if (string.IsNullOrWhiteSpace(legacyKey)
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_AI"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_NOTIFICATION"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_AUTH"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_BLOG"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_LANDING")))
        {
            _logger.LogError("No inter-service API keys configured; internal endpoints will reject all callers.");
            return null;
        }

        if (!InterServiceAuth.TryAuthenticate(extracted.ToString(), legacyKey, out var identity))
        {
            return null;
        }

        // Bound identities must be ai-studio; empty identity = legacy shared key (migration).
        if (identity.Length > 0 && identity != "ai-studio")
        {
            return null;
        }

        return identity.Length > 0 ? identity : "ai-studio";
    }

    /// <summary>
    /// POST /internal/v1/media/import — AI Studio pushes a generated/imported
    /// image here; blog validates (type allowlist + magic bytes + size), stores
    /// via ImageKit, and returns the media_id for post attachment (S36).
    /// Form fields: file (required), user_id (owner, must be active member),
    /// alt_text (optional), post_id (optional — attaches as inline media).
    /// </summary>
    [HttpPost("media/import")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ImportMedia(
        IFormFile file, [FromForm] Guid user_id, [FromForm] string? alt_text = null,
        [FromForm] Guid? post_id = null, CancellationToken ct = default)
    {
        if (AuthenticateCaller() is null)
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "file is required" });
        }

        var memberExists = await _db.BlogMembers.AsNoTracking()
            .AnyAsync(m => m.Id == user_id && m.Status == "active", ct);
        if (!memberExists)
        {
            return BadRequest(new { error = "user_id does not match an active blog member" });
        }

        var (asset, error) = await _media.UploadAsync(
            user_id, file.OpenReadStream(), file.FileName,
            file.ContentType ?? "application/octet-stream", file.Length, alt_text, ct);
        if (asset is null)
        {
            return BadRequest(new { error = error ?? "upload_failed" });
        }

        if (post_id is not null)
        {
            var post = await _db.Posts
                .FirstOrDefaultAsync(p => p.Id == post_id.Value && p.AuthorId == user_id && !p.IsDeleted, ct);
            if (post is null)
            {
                return BadRequest(new { error = "post_id not found or not owned by user_id" });
            }
            var position = await _db.PostMedia.CountAsync(m => m.PostId == post.Id, ct);
            _db.PostMedia.Add(new PostMedia
            {
                Id = Guid.NewGuid(),
                PostId = post.Id,
                MediaAssetId = asset.Id,
                Role = "inline",
                Position = position,
                AltText = alt_text,
                CreatedAt = DateTime.UtcNow,
            });
            await _db.SaveChangesAsync(ct);
        }

        return StatusCode(StatusCodes.Status201Created, new
        {
            media_id = asset.Id,
            url = asset.Url,
            thumbnail_url = asset.ThumbnailUrl,
            content_type = asset.ContentType,
            file_size = asset.FileSize,
        });
    }

    /// <summary>
    /// GET /internal/v1/media?user_id={guid}&amp;q={text}&amp;limit={n}
    /// Lists a member's active media assets for AI Studio library matching (S37).
    /// </summary>
    [HttpGet("media")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListMedia(
        [FromQuery] Guid user_id, [FromQuery] string? q = null,
        [FromQuery] int limit = 50, CancellationToken ct = default)
    {
        if (AuthenticateCaller() is null)
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        var memberExists = await _db.BlogMembers.AsNoTracking()
            .AnyAsync(m => m.Id == user_id && m.Status == "active", ct);
        if (!memberExists)
        {
            return BadRequest(new { error = "user_id does not match an active blog member" });
        }

        var query = _db.MediaAssets.AsNoTracking()
            .Where(m => m.OwnerId == user_id && m.IsActive && m.DeletedAt == null);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(m => m.FileName.Contains(term) || (m.AltText != null && m.AltText.Contains(term)));
        }
        var items = await query
            .OrderByDescending(m => m.CreatedAt)
            .Take(Math.Clamp(limit, 1, 100))
            .Select(m => new
            {
                media_id = m.Id,
                file_name = m.FileName,
                content_type = m.ContentType,
                file_size = m.FileSize,
                url = m.Url,
                thumbnail_url = m.ThumbnailUrl,
                alt_text = m.AltText,
                created_at = m.CreatedAt,
            })
            .ToListAsync(ct);
        return Ok(new { items });
    }

    /// <summary>
    /// GET /internal/v1/content/{postId}?user_id={guid}
    /// Published posts are returned to any authorised caller; drafts/scheduled
    /// are returned only when user_id matches the author AND the member exists.
    /// </summary>
    [HttpGet("content/{postId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetContent(Guid postId, [FromQuery] Guid? userId, CancellationToken ct)
    {
        if (AuthenticateCaller() is null)
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        var post = await _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == postId && !p.IsDeleted, ct);
        if (post is null) return NotFound();

        if (post.Status == PostStatus.Published)
        {
            return Ok(ToContent(post));
        }

        // Non-published: requester must own the post and be a known member.
        if (userId is null || userId.Value != post.AuthorId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new { error = "Draft content is only visible to its author" });
        }

        var memberExists = await _db.BlogMembers.AsNoTracking()
            .AnyAsync(m => m.Id == post.AuthorId && m.Status == "active", ct);
        if (!memberExists)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new { error = "Author member record not active" });
        }

        return Ok(ToContent(post));
    }

    /// <summary>
    /// POST /internal/v1/drafts — idempotent draft creation (v2.1 Appendix B).
    /// Idempotency key = job_id: a repeated job_id returns the existing post.
    /// </summary>
    [HttpPost("drafts")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateDraft([FromBody] JsonElement body, CancellationToken ct)
    {
        if (AuthenticateCaller() is null)
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        // ---- Parse Appendix B payload (defensive: camelCase + snake_case) ----
        var root = body;
        var jobId = ReadGuid(root, "job_id", "jobId");
        var userId = ReadGuid(root, "user_id", "userId");
        var origin = ReadString(root, "origin") ?? PostOrigin.AiAssisted;

        if (jobId is null || userId is null)
        {
            return BadRequest(new { error = "job_id and user_id are required" });
        }
        if (origin is not (PostOrigin.Manual or PostOrigin.AiAssisted or PostOrigin.Autonomous or PostOrigin.Imported))
        {
            return BadRequest(new { error = $"Invalid origin '{origin}'" });
        }

        var result = ReadObject(root, "result") ?? root;
        var title = ReadString(result, "title");
        var bodyHtml = ReadString(result, "body_html", "bodyHtml", "html", "content");
        var bodyMarkdown = ReadString(result, "body_markdown", "bodyMarkdown", "markdown");
        var excerpt = ReadString(result, "excerpt", "summary");
        var scheduledAt = ReadDateTime(root, "scheduled_at", "scheduledAt");

        if (string.IsNullOrWhiteSpace(title))
        {
            return BadRequest(new { error = "result.title is required" });
        }

        // Author must be a known active member — blog never trusts arbitrary user ids.
        var member = await _db.BlogMembers.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == userId.Value && m.Status == "active", ct);
        if (member is null)
        {
            return BadRequest(new { error = "user_id does not match an active blog member" });
        }

        // ---- Idempotency: job_id already produced a post? ----
        var existingPostId = await _db.PostVersions.AsNoTracking()
            .Where(v => v.JobId == jobId.Value)
            .Join(_db.Posts, v => v.PostId, p => p.Id, (v, p) => (Guid?)p.Id)
            .FirstOrDefaultAsync(ct);
        if (existingPostId is not null)
        {
            var existing = await _db.Posts.AsNoTracking()
                .FirstAsync(p => p.Id == existingPostId.Value, ct);
            return Ok(new { post_id = existing.Id, status = existing.Status, duplicate = true });
        }

        // ---- Create draft (sanitized, versioned, outbox event) ----
        var sanitizedHtml = _sanitizer.SanitizeHtml(bodyHtml);
        var post = new Post
        {
            AuthorId = userId.Value,
            Title = title.Trim(),
            Excerpt = excerpt,
            BodyHtml = sanitizedHtml,
            BodyMarkdown = bodyMarkdown,
            Status = scheduledAt is not null ? PostStatus.Scheduled : PostStatus.Draft,
            ScheduledAt = scheduledAt,
            Origin = origin,
            CreatedAt = DateTime.UtcNow
        };
        post.BodyText = _sanitizer.ExtractText(sanitizedHtml);
        var words = (post.BodyText ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        post.WordCount = words;
        post.ReadMinutes = Math.Max(1, (int)Math.Ceiling(words / 200.0));
        post.Slug = await GenerateUniqueSlugAsync(post.Title, post.Id, ct);

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            _db.Posts.Add(post);
            await _db.SaveChangesAsync(ct);

            var nextNumber = await _db.PostVersions
                .Where(v => v.PostId == post.Id)
                .MaxAsync(v => (int?)v.VersionNumber, ct) ?? 0;
            _db.PostVersions.Add(new PostVersion
            {
                PostId = post.Id,
                VersionNumber = nextNumber + 1,
                Title = post.Title,
                BodyHtml = post.BodyHtml,
                BodyMarkdown = post.BodyMarkdown,
                Excerpt = post.Excerpt,
                Actor = "ai",
                ChangeSummary = "AI-generated draft",
                JobId = jobId.Value,
                CreatedAt = DateTime.UtcNow
            });

            // S38: drafts created directly in 'scheduled' status must also
            // enter the scheduled_publications worker queue.
            if (post.Status == PostStatus.Scheduled && post.ScheduledAt is not null)
            {
                _db.ScheduledPublications.Add(new ScheduledPublication
                {
                    Id = Guid.NewGuid(),
                    PostId = post.Id,
                    AuthorId = post.AuthorId,
                    ScheduledAt = post.ScheduledAt.Value,
                    Status = ScheduledPubStatus.Scheduled,
                    NextAttemptAt = post.ScheduledAt.Value,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                });
            }

            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.post.created", "blog.post.created",
                new { postId = post.Id, authorId = post.AuthorId, title = post.Title, slug = post.Slug, status = post.Status, origin = post.Origin, jobId = jobId.Value },
                ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        _logger.LogInformation("AI draft {PostId} created for user {UserId} (job {JobId})", post.Id, userId, jobId);
        return StatusCode(StatusCodes.Status201Created, new { post_id = post.Id, status = post.Status });
    }

    /// <summary>
    /// POST /internal/v1/posts/{id}/schedule — schedule an existing draft/post
    /// for future publishing (S39 automation publish_policy=schedule).
    /// Body: { "scheduled_at": "<iso8601>" }
    /// </summary>
    [HttpPost("posts/{id:guid}/schedule")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SchedulePost(Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (AuthenticateCaller() is null)
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }
        var scheduledAt = ReadDateTime(body, "scheduled_at", "scheduledAt");
        if (scheduledAt is null)
        {
            return BadRequest(new { error = "scheduled_at is required (ISO 8601)" });
        }
        if (scheduledAt <= DateTime.UtcNow)
        {
            return BadRequest(new { error = "scheduled_at must be in the future" });
        }

        var post = await _db.Posts.AsNoTracking()
            .Where(p => p.Id == id && !p.IsDeleted)
            .Select(p => new { p.AuthorId })
            .FirstOrDefaultAsync(ct);
        if (post is null) return NotFound();

        try
        {
            var updated = await _posts.TransitionAsync(
                id, post.AuthorId, isAdmin: true,
                PostStatus.Scheduled, scheduledAt, ct);
            if (updated is null) return NotFound();
            return Ok(new { post_id = updated.Id, status = updated.Status, scheduled_at = updated.ScheduledAt });
        }
        catch (InvalidPostTransitionException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>GET /internal/v1/posts/{id}/status — reconciliation for AI jobs.</summary>
    [HttpGet("posts/{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStatus(Guid id, CancellationToken ct)
    {
        if (AuthenticateCaller() is null)
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        var post = await _db.Posts.AsNoTracking()
            .Where(p => p.Id == id && !p.IsDeleted)
            .Select(p => new { p.Id, p.Status, p.Slug, p.UpdatedAt })
            .FirstOrDefaultAsync(ct);
        if (post is null) return NotFound();

        return Ok(new { post_id = post.Id, status = post.Status, slug = post.Slug, updated_at = post.UpdatedAt });
    }

    /// <summary>
    /// GET /internal/v1/posts/published?limit=&amp;offset= — paged list of published
    /// post ids + updated_at for downstream index reconciliation (S32 ai-studio).
    /// </summary>
    [HttpGet("posts/published")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListPublished(
        [FromQuery] int limit = 100,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        if (AuthenticateCaller() is null)
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        limit = Math.Clamp(limit, 1, 500);
        offset = Math.Max(offset, 0);

        var rows = await _db.Posts.AsNoTracking()
            .Where(p => p.Status == PostStatus.Published && !p.IsDeleted)
            .OrderBy(p => p.Id)
            .Skip(offset)
            .Take(limit)
            .Select(p => new { p.Id, p.UpdatedAt })
            .ToListAsync(ct);

        return Ok(new
        {
            posts = rows.Select(r => new { post_id = r.Id, updated_at = r.UpdatedAt }),
            count = rows.Count,
            offset,
            limit
        });
    }

    // ---- helpers ----

    private static object ToContent(Post p) => new
    {
        post_id = p.Id,
        title = p.Title,
        slug = p.Slug,
        excerpt = p.Excerpt,
        body_html = p.BodyHtml,
        body_markdown = p.BodyMarkdown,
        status = p.Status,
        origin = p.Origin,
        category_id = p.CategoryId,
        category = p.Category?.Name,
        word_count = p.WordCount,
        read_minutes = p.ReadMinutes,
        published_at = p.PublishedAt,
        updated_at = p.UpdatedAt
    };

    private async Task<string> GenerateUniqueSlugAsync(string title, Guid postId, CancellationToken ct)
    {
        var lowered = title.Trim().ToLowerInvariant();
        var slug = System.Text.RegularExpressions.Regex.Replace(lowered, "[^a-z0-9]+", "-").Trim('-');
        if (slug.Length > 350) slug = slug[..350].TrimEnd('-');
        if (string.IsNullOrEmpty(slug)) slug = "post";

        var candidate = slug;
        var suffix = 2;
        while (await _db.Posts.AnyAsync(p => p.Slug == candidate && !p.IsDeleted && p.Id != postId, ct))
        {
            var suffixText = $"-{suffix++}";
            candidate = slug.Length + suffixText.Length <= 350
                ? slug + suffixText
                : slug[..(350 - suffixText.Length)] + suffixText;
        }
        return candidate;
    }

    private static string? ReadString(JsonElement el, params string[] names)
    {
        foreach (var name in names)
        {
            if (el.ValueKind == JsonValueKind.Object
                && el.TryGetProperty(name, out var prop)
                && prop.ValueKind == JsonValueKind.String)
            {
                var s = prop.GetString();
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
        }
        return null;
    }

    private static Guid? ReadGuid(JsonElement el, params string[] names)
    {
        foreach (var name in names)
        {
            if (el.ValueKind == JsonValueKind.Object
                && el.TryGetProperty(name, out var prop))
            {
                if (prop.ValueKind == JsonValueKind.String
                    && Guid.TryParse(prop.GetString(), out var g)) return g;
            }
        }
        return null;
    }

    private static DateTime? ReadDateTime(JsonElement el, params string[] names)
    {
        foreach (var name in names)
        {
            if (el.ValueKind == JsonValueKind.Object
                && el.TryGetProperty(name, out var prop)
                && prop.ValueKind == JsonValueKind.String
                && DateTime.TryParse(prop.GetString(), out var dt))
            {
                return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
            }
        }
        return null;
    }

    private static JsonElement? ReadObject(JsonElement el, string name)
    {
        if (el.ValueKind == JsonValueKind.Object
            && el.TryGetProperty(name, out var prop)
            && prop.ValueKind == JsonValueKind.Object)
        {
            return prop;
        }
        return null;
    }
}
