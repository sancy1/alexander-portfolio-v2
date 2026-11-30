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
    private readonly BlogService.Infrastructure.Services.UrlImportService _urlImport;
    private readonly BlogService.Infrastructure.Services.AchievementService _achievements;
    private readonly ILogger<PostsController> _logger;

    public PostsController(
        PostService posts,
        IAuthContext auth,
        ISecurityEventLogger securityLog,
        BlogService.Infrastructure.Persistence.AppDbContext db,
        BlogService.Infrastructure.Services.UrlImportService urlImport,
        BlogService.Infrastructure.Services.AchievementService achievements,
        ILogger<PostsController> logger)
    {
        _posts = posts;
        _auth = auth;
        _securityLog = securityLog;
        _db = db;
        _urlImport = urlImport;
        _achievements = achievements;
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

    /// <summary>
    /// Import a post as a draft (S36). JSON body:
    /// { type: "paste"|"url", content?, url?, title? }
    /// paste → markdown/text body; url → SSRF-guarded fetch, HTML sanitized.
    /// </summary>
    [HttpPost("import")]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Import([FromBody] ImportPostRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();

        string? title = request.Title;
        string? bodyHtml = null;
        string? bodyMarkdown = null;
        string? excerpt = null;

        switch (request.Type?.ToLowerInvariant())
        {
            case "paste":
                if (string.IsNullOrWhiteSpace(request.Content))
                    return BadRequest(new { error = "content is required for paste import" });
                bodyMarkdown = request.Content;
                bodyHtml = MarkdownToHtml(request.Content);
                excerpt = Truncate(UrlImportService.ToPlainText(request.Content), 300);
                break;

            case "url":
                if (string.IsNullOrWhiteSpace(request.Url))
                    return BadRequest(new { error = "url is required for url import" });
                var fetched = await _urlImport.FetchAsync(request.Url, ct);
                if (!fetched.Success)
                    return BadRequest(new { error = fetched.Error ?? "fetch_failed" });
                title ??= UrlImportService.ExtractTitle(fetched.Html!);
                bodyHtml = fetched.Html;
                bodyMarkdown = UrlImportService.ToPlainText(fetched.Html!);
                excerpt = Truncate(bodyMarkdown, 300);
                break;

            default:
                return BadRequest(new { error = "type must be 'paste' or 'url'" });
        }

        if (string.IsNullOrWhiteSpace(title))
            title = "Imported post";

        try
        {
            var post = await _posts.CreateDraftAsync(
                auth.UserId, title, excerpt, bodyHtml, bodyMarkdown,
                request.CategoryId, ct, origin: PostOrigin.Imported);
            return CreatedAtAction(nameof(GetById), new { id = post.Id }, ToResponse(post));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to import post for user {UserId}", auth.UserId);
            return StatusCode(500, new { error = "Failed to import post" });
        }
    }

    /// <summary>
    /// Import a post from an uploaded .md/.html/.txt file (S36, multipart).
    /// </summary>
    [HttpPost("import-file")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ImportFile(
        IFormFile file, [FromForm] string? title = null, CancellationToken ct = default)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "file is required" });
        if (file.Length > 2 * 1024 * 1024)
            return BadRequest(new { error = "file_too_large" });

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".md" or ".markdown" or ".html" or ".htm" or ".txt"))
            return BadRequest(new { error = "unsupported_file_type" });

        string content;
        using (var reader = new StreamReader(file.OpenReadStream()))
        {
            content = await reader.ReadToEndAsync(ct);
        }

        string? bodyHtml;
        string? bodyMarkdown;
        if (ext is ".html" or ".htm")
        {
            bodyHtml = content;
            bodyMarkdown = UrlImportService.ToPlainText(content);
        }
        else
        {
            bodyMarkdown = content;
            bodyHtml = MarkdownToHtml(content);
        }

        try
        {
            var post = await _posts.CreateDraftAsync(
                auth.UserId, title ?? Path.GetFileNameWithoutExtension(file.FileName),
                Truncate(UrlImportService.ToPlainText(content), 300),
                bodyHtml, bodyMarkdown, null, ct, origin: PostOrigin.Imported);
            return CreatedAtAction(nameof(GetById), new { id = post.Id }, ToResponse(post));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to import file post for user {UserId}", auth.UserId);
            return StatusCode(500, new { error = "Failed to import post" });
        }
    }

    /// <summary>List media attached to a post (owner only).</summary>
    [HttpGet("{id:guid}/media")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListMedia(Guid id, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        var post = await _db.Posts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ct);
        if (post is null || (post.AuthorId != auth.UserId && !auth.IsAdmin)) return NotFound();

        var items = await _db.PostMedia.AsNoTracking()
            .Where(m => m.PostId == id)
            .OrderBy(m => m.Position)
            .Join(_db.MediaAssets, m => m.MediaAssetId, a => a.Id,
                (m, a) => new
                {
                    m.Id, m.Role, m.Position, m.AltText,
                    mediaId = a.Id, url = a.Url, thumbnailUrl = a.ThumbnailUrl,
                    contentType = a.ContentType, fileSize = a.FileSize,
                })
            .ToListAsync(ct);
        return Ok(new { items });
    }

    /// <summary>Attach an owned media asset to a post (S36).</summary>
    [HttpPost("{id:guid}/media")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AttachMedia(Guid id, [FromBody] AttachMediaRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();

        var post = await _db.Posts
            .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ct);
        if (post is null || (post.AuthorId != auth.UserId && !auth.IsAdmin)) return NotFound();

        var asset = await _db.MediaAssets.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.MediaId && a.OwnerId == auth.UserId
                && a.IsActive && a.DeletedAt == null, ct);
        if (asset is null) return BadRequest(new { error = "media_not_found_or_not_owned" });

        var role = request.Role?.ToLowerInvariant() is "gallery" or "attachment" ? request.Role.ToLowerInvariant() : "inline";
        var position = await _db.PostMedia.CountAsync(m => m.PostId == id, ct);
        var link = new PostMedia
        {
            Id = Guid.NewGuid(),
            PostId = id,
            MediaAssetId = asset.Id,
            Role = role,
            Position = position,
            AltText = request.AltText,
            CreatedAt = DateTime.UtcNow,
        };
        _db.PostMedia.Add(link);
        await _db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, new { id = link.Id, mediaId = asset.Id, url = asset.Url });
    }

    /// <summary>Detach media from a post (owner only).</summary>
    [HttpDelete("{id:guid}/media/{mediaLinkId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DetachMedia(Guid id, Guid mediaLinkId, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        var post = await _db.Posts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ct);
        if (post is null || (post.AuthorId != auth.UserId && !auth.IsAdmin)) return NotFound();

        var link = await _db.PostMedia
            .FirstOrDefaultAsync(m => m.Id == mediaLinkId && m.PostId == id, ct);
        if (link is null) return NotFound();
        _db.PostMedia.Remove(link);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Minimal markdown → HTML (headings, lists, bold/italic, links, paragraphs).</summary>
    private static string MarkdownToHtml(string markdown)
    {
        var escaped = System.Net.WebUtility.HtmlEncode(markdown);
        var html = System.Text.RegularExpressions.Regex.Replace(escaped,
            @"^######\s+(.+)$", "<h6>$1</h6>", System.Text.RegularExpressions.RegexOptions.Multiline);
        html = System.Text.RegularExpressions.Regex.Replace(html,
            @"^###\s+(.+)$", "<h3>$1</h3>", System.Text.RegularExpressions.RegexOptions.Multiline);
        html = System.Text.RegularExpressions.Regex.Replace(html,
            @"^##\s+(.+)$", "<h2>$1</h2>", System.Text.RegularExpressions.RegexOptions.Multiline);
        html = System.Text.RegularExpressions.Regex.Replace(html,
            @"^#\s+(.+)$", "<h1>$1</h1>", System.Text.RegularExpressions.RegexOptions.Multiline);
        html = System.Text.RegularExpressions.Regex.Replace(html,
            @"\*\*(.+?)\*\*", "<strong>$1</strong>", System.Text.RegularExpressions.RegexOptions.Singleline);
        html = System.Text.RegularExpressions.Regex.Replace(html,
            @"\*(.+?)\*", "<em>$1</em>", System.Text.RegularExpressions.RegexOptions.Singleline);
        html = System.Text.RegularExpressions.Regex.Replace(html,
            @"\[([^\]]+)\]\((https?://[^)\s]+)\)", "<a href=\"$2\">$1</a>", System.Text.RegularExpressions.RegexOptions.Singleline);
        // paragraphs: double-newline separated blocks
        var blocks = html.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
        var sb = new System.Text.StringBuilder();
        foreach (var block in blocks)
        {
            var b = block.Trim();
            if (b.StartsWith("<h") || b.StartsWith("<ul") || b.StartsWith("<ol")) { sb.Append(b).Append('\n'); continue; }
            var lines = b.Split('\n');
            var isList = lines.All(l => l.TrimStart().StartsWith("- ") || l.TrimStart().StartsWith("* "));
            if (isList)
            {
                sb.Append("<ul>");
                foreach (var l in lines) sb.Append("<li>").Append(l.TrimStart()[2..]).Append("</li>");
                sb.Append("</ul>\n");
            }
            else
            {
                sb.Append("<p>").Append(b.Replace("\n", "<br/>")).Append("</p>\n");
            }
        }
        return sb.ToString();
    }

    private static string? Truncate(string? s, int max) =>
        s is null ? null : s.Length <= max ? s : s[..max];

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
        // S20: q uses FTS + trigram search; without q the standard listing applies.
        var (items, total) = !string.IsNullOrWhiteSpace(q)
            ? (await _posts.SearchPublishedAsync(q, page, pageSize, categoryId, tagId, ct))
                ?? (Array.Empty<Post>(), 0)
            : await _posts.ListPublishedAsync(page, pageSize, categoryId, tagId, q, sort, ct);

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

    /// <summary>"Did you mean" title suggestions via trigram similarity (S20). Anonymous.</summary>
    [HttpGet("suggest")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Suggest([FromQuery] string q, [FromQuery] int limit = 5, CancellationToken ct = default)
    {
        var items = await _posts.SuggestTitlesAsync(q ?? string.Empty, limit, ct);
        return Ok(new { items });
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

    /// <summary>
    /// RSS 2.0 feed of an author's published posts.
    /// GET /api/v1/blog/feed/{username} — anonymous, for feed readers / integrations.
    /// </summary>
    [HttpGet("/api/v1/blog/feed/{username}")]
    [AllowAnonymous]
    [Produces("application/rss+xml")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AuthorFeed(string username, CancellationToken ct = default)
    {
        var (member, items, _) = await _posts.ListByAuthorUsernameAsync(username, 1, 50, ct);
        if (member is null) return NotFound();

        var baseUrl = (Environment.GetEnvironmentVariable("PUBLIC_BASE_URL")
                       ?? $"{Request.Scheme}://{Request.Host}").TrimEnd('/');
        var siteUrl = $"{baseUrl}/u/{member.Username}";
        var feedUrl = $"{baseUrl}/api/v1/blog/feed/{member.Username}";

        var sb = new System.Text.StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        sb.Append("<rss version=\"2.0\" xmlns:atom=\"http://www.w3.org/2005/Atom\" xmlns:content=\"http://purl.org/rss/1.0/modules/content/\">\n");
        sb.Append("<channel>\n");
        sb.Append($"<title>{System.Security.SecurityElement.Escape(member.DisplayName ?? member.Username ?? username)}</title>\n");
        sb.Append($"<link>{System.Security.SecurityElement.Escape(siteUrl)}</link>\n");
        sb.Append($"<description>{System.Security.SecurityElement.Escape(member.Bio ?? $"Posts by {member.DisplayName ?? member.Username}")}</description>\n");
        sb.Append($"<language>en-us</language>\n");
        sb.Append($"<lastBuildDate>{DateTime.UtcNow:R}</lastBuildDate>\n");
        sb.Append($"<atom:link href=\"{System.Security.SecurityElement.Escape(feedUrl)}\" rel=\"self\" type=\"application/rss+xml\"/>\n");

        foreach (var p in items.Where(p => p.PublishedAt.HasValue).OrderByDescending(p => p.PublishedAt))
        {
            var postUrl = $"{baseUrl}/blog/{p.Slug}";
            sb.Append("<item>\n");
            sb.Append($"<title>{System.Security.SecurityElement.Escape(p.Title)}</title>\n");
            sb.Append($"<link>{System.Security.SecurityElement.Escape(postUrl)}</link>\n");
            sb.Append($"<guid isPermaLink=\"true\">{System.Security.SecurityElement.Escape(postUrl)}</guid>\n");
            sb.Append($"<pubDate>{p.PublishedAt!.Value:R}</pubDate>\n");
            if (!string.IsNullOrEmpty(p.Excerpt))
                sb.Append($"<description>{System.Security.SecurityElement.Escape(p.Excerpt)}</description>\n");
            if (!string.IsNullOrEmpty(p.BodyHtml))
            {
                // Prevent CDATA breakout: "]]>" would close the section early
                var safeBody = p.BodyHtml.Replace("]]>", "]]]]><![CDATA[>");
                sb.Append($"<content:encoded><![CDATA[{safeBody}]]></content:encoded>\n");
            }
            sb.Append("</item>\n");
        }

        sb.Append("</channel>\n</rss>");
        return Content(sb.ToString(), "application/rss+xml; charset=utf-8");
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
            if (post.Status == PostStatus.Published)
                await _achievements.EvaluateAsync(post.AuthorId, ct);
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

    /// <summary>Schedule a post for future publishing (S38). Body: { scheduledAt }.</summary>
    [HttpPost("{id:guid}/schedule")]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Schedule(Guid id, [FromBody] SchedulePostRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        if (request.ScheduledAt is null || request.ScheduledAt <= DateTime.UtcNow)
            return BadRequest(new { error = "scheduledAt must be a future UTC timestamp" });

        try
        {
            var post = await _posts.TransitionAsync(id, auth.UserId, auth.IsAdmin,
                PostStatus.Scheduled, request.ScheduledAt, ct);
            if (post is null) return NotFound();
            return Ok(ToResponse(post));
        }
        catch (InvalidPostTransitionException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>Reschedule an already-scheduled post (S38). Body: { scheduledAt }.</summary>
    [HttpPut("{id:guid}/schedule")]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reschedule(Guid id, [FromBody] SchedulePostRequest request, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();
        if (request.ScheduledAt is null || request.ScheduledAt <= DateTime.UtcNow)
            return BadRequest(new { error = "scheduledAt must be a future UTC timestamp" });

        try
        {
            var post = await _posts.RescheduleAsync(id, auth.UserId, auth.IsAdmin, request.ScheduledAt.Value, ct);
            if (post is null) return NotFound();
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

    /// <summary>Cancel a scheduled post — returns it to draft (S38).</summary>
    [HttpDelete("{id:guid}/schedule")]
    [ProducesResponseType(typeof(PostResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelSchedule(Guid id, CancellationToken ct)
    {
        var auth = _auth.Current;
        if (!auth.IsAuthenticated) return Unauthorized();

        try
        {
            var post = await _posts.TransitionAsync(id, auth.UserId, auth.IsAdmin,
                PostStatus.Draft, scheduledAt: null, ct);
            if (post is null) return NotFound();
            return Ok(ToResponse(post));
        }
        catch (InvalidPostTransitionException ex)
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
