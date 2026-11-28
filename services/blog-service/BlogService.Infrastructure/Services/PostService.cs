// File: BlogService.Infrastructure/Services/PostService.cs
// layer:    Infrastructure / Services
// purpose:  Post CRUD + status transitions + slug/word-count computation +
//           outbox emission, all inside one resilient transaction (S07).
// spec:     BLOG_SCHEMA_MERGED.md 4.3; plan S07 items 3-5.

using System.Text.RegularExpressions;
using BlogService.Application.Interfaces.Messaging;
using BlogService.Domain.Entities;
using BlogService.Domain.Services;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Resilience;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BlogService.Infrastructure.Services;

/// <summary>Result of a post mutation.</summary>
public sealed record PostMutationResult(Post Post, string EventType);

/// <summary>
/// Application service for post writes. Every mutation runs inside
/// ExecuteInResilientTransactionAsync so the domain change and the outbox
/// event commit atomically (at-least-once delivery contract).
/// </summary>
public sealed class PostService
{
    private static readonly Regex SlugInvalidChars = new("[^a-z0-9]+", RegexOptions.Compiled);
    private static readonly Regex HtmlTags = new("<[^>]+>", RegexOptions.Compiled);
    private const int SlugMaxLength = 350;
    private const int WordsPerMinute = 200;

    private readonly AppDbContext _db;
    private readonly IOutboxEmitter _outbox;
    private readonly ILogger<PostService> _logger;

    public PostService(AppDbContext db, IOutboxEmitter outbox, ILogger<PostService> logger)
    {
        _db = db;
        _outbox = outbox;
        _logger = logger;
    }

    /// <summary>Create a draft post owned by <paramref name="authorId"/>.</summary>
    public async Task<Post> CreateDraftAsync(
        Guid authorId, string title, string? excerpt, string? bodyHtml, string? bodyMarkdown,
        Guid? categoryId, CancellationToken ct = default)
    {
        var post = new Post
        {
            AuthorId = authorId,
            Title = title.Trim(),
            Excerpt = excerpt,
            BodyHtml = bodyHtml ?? string.Empty,
            BodyMarkdown = bodyMarkdown,
            CategoryId = categoryId,
            Status = PostStatus.Draft,
            Origin = PostOrigin.Manual,
            CreatedAt = DateTime.UtcNow
        };
        ApplyComputedFields(post);
        post.Slug = await GenerateUniqueSlugAsync(post.Title, post.Id, ct);

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            _db.Posts.Add(post);
            await _db.SaveChangesAsync(ct);
            await _outbox.EmitAsync(
                authorId, "user", "blog.post.created", "blog.post.created",
                new { postId = post.Id, authorId, title = post.Title, slug = post.Slug, status = post.Status },
                ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        _logger.LogInformation("Post {PostId} created by {AuthorId}", post.Id, authorId);
        return post;
    }

    /// <summary>Update an owned post's editable fields. Status changes go through TransitionAsync.</summary>
    public async Task<Post?> UpdateAsync(
        Guid postId, Guid authorId, bool isAdmin,
        string? title, string? excerpt, string? bodyHtml, string? bodyMarkdown,
        Guid? categoryId, string? metaTitle, string? metaDescription, string? focusKeyword,
        CancellationToken ct = default)
    {
        var post = await _db.Posts.FirstOrDefaultAsync(
            p => p.Id == postId && !p.IsDeleted, ct);
        if (post is null) return null;
        if (post.AuthorId != authorId && !isAdmin) return null; // ownership enforced by caller policy too

        var slugChanged = false;
        if (title is not null && title.Trim() != post.Title)
        {
            post.Title = title.Trim();
            slugChanged = true;
        }
        if (excerpt is not null) post.Excerpt = excerpt;
        if (bodyHtml is not null) post.BodyHtml = bodyHtml;
        if (bodyMarkdown is not null) post.BodyMarkdown = bodyMarkdown;
        if (categoryId is not null) post.CategoryId = categoryId;
        if (metaTitle is not null) post.MetaTitle = metaTitle;
        if (metaDescription is not null) post.MetaDescription = metaDescription;
        if (focusKeyword is not null) post.FocusKeyword = focusKeyword;

        ApplyComputedFields(post);
        if (slugChanged)
        {
            post.Slug = await GenerateUniqueSlugAsync(post.Title, post.Id, ct);
        }
        post.UpdatedAt = DateTime.UtcNow;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            await _db.SaveChangesAsync(ct);
            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.post.updated", "blog.post.updated",
                new { postId = post.Id, authorId = post.AuthorId, title = post.Title, slug = post.Slug, status = post.Status },
                ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        return post;
    }

    /// <summary>Soft-delete an owned post.</summary>
    public async Task<bool> SoftDeleteAsync(Guid postId, Guid authorId, bool isAdmin, string? reason, CancellationToken ct = default)
    {
        var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId && !p.IsDeleted, ct);
        if (post is null) return false;
        if (post.AuthorId != authorId && !isAdmin) return false;

        post.IsDeleted = true;
        post.DeletedAt = DateTime.UtcNow;
        post.DeletedReason = reason;
        post.PermanentDeleteAt = DateTime.UtcNow.AddDays(30); // retention job horizon
        post.UpdatedAt = DateTime.UtcNow;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            await _db.SaveChangesAsync(ct);
            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.post.deleted", "blog.post.deleted",
                new { postId = post.Id, authorId = post.AuthorId, slug = post.Slug },
                ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        return true;
    }

    /// <summary>Legal status transition (draft→scheduled→published→archived, etc.).</summary>
    public async Task<Post?> TransitionAsync(
        Guid postId, Guid authorId, bool isAdmin, string targetStatus,
        DateTime? scheduledAt, CancellationToken ct = default)
    {
        var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId && !p.IsDeleted, ct);
        if (post is null) return null;
        if (post.AuthorId != authorId && !isAdmin) return null;

        var from = post.Status;
        var to = PostStatusMachine.EnsureTransition(from, targetStatus);

        post.Status = to;
        if (to == PostStatus.Published && post.PublishedAt is null)
        {
            post.PublishedAt = DateTime.UtcNow;
        }
        if (to == PostStatus.Scheduled)
        {
            post.ScheduledAt = scheduledAt ?? throw new ArgumentException(
                "scheduledAt is required when transitioning to scheduled.", nameof(scheduledAt));
        }
        else
        {
            post.ScheduledAt = null;
        }
        if (to == PostStatus.Draft)
        {
            // unpublish keeps published_at for history
        }
        post.UpdatedAt = DateTime.UtcNow;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            await _db.SaveChangesAsync(ct);
            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.post.updated", "blog.post.updated",
                new
                {
                    postId = post.Id,
                    authorId = post.AuthorId,
                    title = post.Title,
                    slug = post.Slug,
                    status = post.Status,
                    fromStatus = from,
                    publishedAt = post.PublishedAt
                },
                ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        return post;
    }

    /// <summary>Get a single non-deleted post by id (any status — caller filters for public reads).</summary>
    public Task<Post?> GetByIdAsync(Guid postId, CancellationToken ct = default)
        => _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == postId && !p.IsDeleted, ct);

    /// <summary>List posts for an author (owner view — includes drafts).</summary>
    public async Task<IReadOnlyList<Post>> ListByAuthorAsync(Guid authorId, int limit, CancellationToken ct = default)
        => await _db.Posts.AsNoTracking()
            .Where(p => p.AuthorId == authorId && !p.IsDeleted)
            .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
            .Take(Math.Clamp(limit, 1, 100))
            .ToListAsync(ct);

    // ---- helpers ----

    private static void ApplyComputedFields(Post post)
    {
        var text = HtmlTags.Replace(post.BodyHtml ?? string.Empty, " ");
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        post.WordCount = words;
        post.ReadMinutes = Math.Max(1, (int)Math.Ceiling(words / (double)WordsPerMinute));
    }

    private async Task<string> GenerateUniqueSlugAsync(string title, Guid postId, CancellationToken ct)
    {
        var baseSlug = Slugify(title);
        if (string.IsNullOrEmpty(baseSlug)) baseSlug = "post";

        var candidate = baseSlug;
        var suffix = 2;
        while (await _db.Posts.AnyAsync(
            p => p.Slug == candidate && !p.IsDeleted && p.Id != postId, ct))
        {
            var suffixText = $"-{suffix++}";
            candidate = baseSlug.Length + suffixText.Length <= SlugMaxLength
                ? baseSlug + suffixText
                : baseSlug[..(SlugMaxLength - suffixText.Length)] + suffixText;
        }
        return candidate;
    }

    private static string Slugify(string title)
    {
        var lowered = title.Trim().ToLowerInvariant();
        var slug = SlugInvalidChars.Replace(lowered, "-");
        slug = slug.Trim('-');
        return slug.Length > SlugMaxLength ? slug[..SlugMaxLength].TrimEnd('-') : slug;
    }
}
