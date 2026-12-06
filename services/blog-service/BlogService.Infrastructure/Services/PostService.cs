// File: BlogService.Infrastructure/Services/PostService.cs
// layer:    Infrastructure / Services
// purpose:  Post CRUD + status transitions + slug/word-count computation +
//           outbox emission, all inside one resilient transaction (S07).
// spec:     BLOG_SCHEMA_MERGED.md 4.3; plan S07 items 3-5.

using System.Data;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using BlogService.Application.Interfaces;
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
    private const int SlugMaxLength = 350;
    private const int WordsPerMinute = 200;

    private readonly AppDbContext _db;
    private readonly IOutboxEmitter _outbox;
    private readonly IContentSanitizer _sanitizer;
    private readonly ILogger<PostService> _logger;
    private readonly ISearchIndexPublisher? _searchIndex;

    public PostService(
        AppDbContext db,
        IOutboxEmitter outbox,
        IContentSanitizer sanitizer,
        ILogger<PostService> logger,
        ISearchIndexPublisher? searchIndex = null)
    {
        _db = db;
        _outbox = outbox;
        _sanitizer = sanitizer;
        _logger = logger;
        _searchIndex = searchIndex;
    }

    /// <summary>Create a draft post owned by <paramref name="authorId"/>.</summary>
    public async Task<Post> CreateDraftAsync(
        Guid authorId, string title, string? excerpt, string? bodyHtml, string? bodyMarkdown,
        Guid? categoryId, CancellationToken ct = default, string? origin = null)
    {
        var post = new Post
        {
            AuthorId = authorId,
            Title = title.Trim(),
            Excerpt = excerpt,
            BodyHtml = _sanitizer.SanitizeHtml(bodyHtml),
            BodyMarkdown = bodyMarkdown,
            CategoryId = categoryId,
            Status = PostStatus.Draft,
            Origin = origin ?? PostOrigin.Manual,
            CreatedAt = DateTime.UtcNow
        };
        ApplyComputedFields(post);
        post.Slug = await GenerateUniqueSlugAsync(post.Title, post.Id, ct);

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            _db.Posts.Add(post);
            await _db.SaveChangesAsync(ct);
            await SnapshotVersionAsync(post, "user", "Initial draft", null, ct);
            await _outbox.EmitAsync(
                authorId, "user", "blog.post.created", "blog.post.created",
                new { postId = post.Id, authorId, title = post.Title, slug = post.Slug, status = post.Status },
                ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        _logger.LogInformation("Post {PostId} created by {AuthorId}", post.Id, authorId);
        await PublishSearchIndexAsync(post, "create", ct);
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
        if (bodyHtml is not null) post.BodyHtml = _sanitizer.SanitizeHtml(bodyHtml);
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
        post.Version += 1;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            await _db.SaveChangesAsync(ct);
            await SnapshotVersionAsync(post, "user", "Update", null, ct);
            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.post.updated", "blog.post.updated",
                new { postId = post.Id, authorId = post.AuthorId, title = post.Title, slug = post.Slug, status = post.Status },
                ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        await PublishSearchIndexAsync(post, "update", ct);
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
        post.Version += 1;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            await _db.SaveChangesAsync(ct);
            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.post.deleted", "blog.post.deleted",
                new { postId = post.Id, authorId = post.AuthorId, slug = post.Slug },
                ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        await PublishSearchIndexAsync(post, "delete", ct);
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
        if (from == to) return post; // same-status no-op (S38 exactly-once guard)

        // Publish payload needs category + tags (v2.1 §3.2 contract).
        string? categoryName = null;
        List<string> tagNames = new();
        if (to == PostStatus.Published)
        {
            categoryName = post.CategoryId is null ? null
                : await _db.Categories.Where(c => c.Id == post.CategoryId)
                    .Select(c => c.Name).FirstOrDefaultAsync(ct);
            tagNames = await _db.PostTags
                .Where(pt => pt.PostId == post.Id)
                .Join(_db.Tags, pt => pt.TagId, t => t.Id, (pt, t) => t.Name)
                .ToListAsync(ct);
        }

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
        post.Version += 1;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            await _db.SaveChangesAsync(ct);
            // S38: keep scheduled_publications queue in sync with post status.
            await SyncScheduledPublicationAsync(post, from, to, scheduledAt, ct);
            // Publish is its own event type (S09); other transitions stay blog.post.updated.
            if (to == PostStatus.Published)
            {
                await _outbox.EmitAsync(
                    post.AuthorId, "user", "blog.post.published", "blog.post.published",
                    new
                    {
                        postId = post.Id,
                        title = post.Title,
                        slug = post.Slug,
                        authorId = post.AuthorId,
                        category = categoryName,
                        tags = tagNames,
                        publishedAt = post.PublishedAt
                    },
                    ct: ct);
            }
            else
            {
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
            }
            await _db.SaveChangesAsync(ct);
        }, ct);

        await PublishSearchIndexAsync(post, to == PostStatus.Archived ? "delete" : "update", ct);
        return post;
    }

    /// <summary>
    /// S38: move a scheduled post's time without leaving the scheduled state.
    /// Updates posts.scheduled_at + the pending queue row; emits blog.post.scheduled.
    /// </summary>
    public async Task<Post?> RescheduleAsync(
        Guid postId, Guid authorId, bool isAdmin, DateTime newScheduledAt, CancellationToken ct = default)
    {
        var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId && !p.IsDeleted, ct);
        if (post is null) return null;
        if (post.AuthorId != authorId && !isAdmin) return null;
        if (post.Status != PostStatus.Scheduled)
            throw new InvalidPostTransitionException(post.Status, "reschedule");
        if (newScheduledAt <= DateTime.UtcNow)
            throw new ArgumentException("scheduledAt must be in the future.", nameof(newScheduledAt));

        post.ScheduledAt = newScheduledAt;
        post.UpdatedAt = DateTime.UtcNow;
        post.Version += 1;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            var pending = await _db.ScheduledPublications
                .Where(s => s.PostId == post.Id && s.Status == ScheduledPubStatus.Scheduled)
                .ToListAsync(ct);
            foreach (var s in pending)
            {
                s.ScheduledAt = newScheduledAt;
                s.NextAttemptAt = newScheduledAt;
                s.UpdatedAt = DateTime.UtcNow;
            }
            if (pending.Count == 0)
            {
                _db.ScheduledPublications.Add(new ScheduledPublication
                {
                    Id = Guid.NewGuid(),
                    PostId = post.Id,
                    AuthorId = post.AuthorId,
                    ScheduledAt = newScheduledAt,
                    Status = ScheduledPubStatus.Scheduled,
                    NextAttemptAt = newScheduledAt,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                });
            }
            await _db.SaveChangesAsync(ct);
            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.post.scheduled", "blog.post.scheduled",
                new
                {
                    postId = post.Id,
                    title = post.Title,
                    slug = post.Slug,
                    authorId = post.AuthorId,
                    scheduledAt = newScheduledAt,
                    rescheduled = true,
                },
                ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        return post;
    }

    /// <summary>
    /// S38: mirror post schedule state into scheduled_publications (worker queue)
    /// and emit blog.post.scheduled when a post is (re)scheduled.
    /// </summary>
    private async Task SyncScheduledPublicationAsync(
        Post post, string from, string to, DateTime? scheduledAt, CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        if (to == PostStatus.Scheduled)
        {
            // Cancel any prior pending schedule for this post, then enqueue fresh.
            var pending = await _db.ScheduledPublications
                .Where(s => s.PostId == post.Id && s.Status == ScheduledPubStatus.Scheduled)
                .ToListAsync(ct);
            foreach (var s in pending)
            {
                s.Status = ScheduledPubStatus.Cancelled;
                s.UpdatedAt = now;
            }
            _db.ScheduledPublications.Add(new ScheduledPublication
            {
                Id = Guid.NewGuid(),
                PostId = post.Id,
                AuthorId = post.AuthorId,
                ScheduledAt = post.ScheduledAt ?? scheduledAt ?? now,
                Status = ScheduledPubStatus.Scheduled,
                NextAttemptAt = post.ScheduledAt ?? scheduledAt,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.post.scheduled", "blog.post.scheduled",
                new
                {
                    postId = post.Id,
                    title = post.Title,
                    slug = post.Slug,
                    authorId = post.AuthorId,
                    scheduledAt = post.ScheduledAt ?? scheduledAt,
                },
                ct: ct);
        }
        else if (from == PostStatus.Scheduled && to != PostStatus.Published)
        {
            // Left the scheduled state (cancel / unpublish / archive) — drop pending rows.
            var pending = await _db.ScheduledPublications
                .Where(s => s.PostId == post.Id && s.Status == ScheduledPubStatus.Scheduled)
                .ToListAsync(ct);
            foreach (var s in pending)
            {
                s.Status = ScheduledPubStatus.Cancelled;
                s.UpdatedAt = now;
            }
        }

        if (to == PostStatus.Published)
        {
            var due = await _db.ScheduledPublications
                .Where(s => s.PostId == post.Id && s.Status == ScheduledPubStatus.Scheduled)
                .ToListAsync(ct);
            foreach (var s in due)
            {
                s.Status = ScheduledPubStatus.Published;
                s.PublishedAt = post.PublishedAt ?? now;
                s.UpdatedAt = now;
            }
        }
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

    // ---- public reads (S09) ----

    /// <summary>Paginated public list — published posts only. S20: q search + sort.</summary>
    public async Task<(IReadOnlyList<Post> Items, int Total)> ListPublishedAsync(
        int page, int pageSize, Guid? categoryId, Guid? tagId,
        string? q = null, string sort = "newest", CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.Status == PostStatus.Published && !p.IsDeleted);

        if (categoryId is not null)
        {
            query = query.Where(p => p.CategoryId == categoryId);
        }
        if (tagId is not null)
        {
            query = query.Where(p => p.PostTags.Any(pt => pt.TagId == tagId));
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = $"%{q.Trim()[..Math.Min(q.Trim().Length, 200)]}%";
            query = query.Where(p =>
                EF.Functions.ILike(p.Title, term)
                || (p.Excerpt != null && EF.Functions.ILike(p.Excerpt, term))
                || (p.BodyText != null && EF.Functions.ILike(p.BodyText, term)));
        }

        var total = await query.CountAsync(ct);
        var ordered = sort switch
        {
            "popular" => query.OrderByDescending(p => p.ViewCount),
            "trending" => query.OrderByDescending(p => p.ViewCount + p.LikeCount * 2 + p.CommentCount * 3),
            "oldest" => query.OrderBy(p => p.PublishedAt),
            _ => query.OrderByDescending(p => p.PublishedAt),
        };
        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    /// <summary>
    /// Full-text + trigram search over published posts (S20). Uses the
    /// search_vector tsvector column with websearch_to_tsquery, falling back to
    /// pg_trgm similarity on title/slug. Returns null for empty/oversized queries.
    /// </summary>
    public async Task<(IReadOnlyList<Post> Items, int Total)?> SearchPublishedAsync(
        string q, int page, int pageSize, Guid? categoryId, Guid? tagId, CancellationToken ct = default)
    {
        var term = q.Trim();
        if (term.Length == 0 || term.Length > 200) return null;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var where = new StringBuilder(@"
WHERE p.status = 'published' AND p.is_deleted = false
  AND (p.search_vector @@ websearch_to_tsquery('english', {0})
       OR p.title % {0} OR p.slug % {0})");
        var args = new List<object?> { term };
        if (categoryId is not null)
        {
            where.Append($" AND p.category_id = {{{args.Count}}}");
            args.Add(categoryId.Value);
        }
        if (tagId is not null)
        {
            where.Append($" AND EXISTS (SELECT 1 FROM blog.post_tags pt WHERE pt.post_id = p.id AND pt.tag_id = {{{args.Count}}})");
            args.Add(tagId.Value);
        }

        var countSql = $"SELECT COUNT(*)::int FROM blog.posts p {where}";
        var total = await _db.Database
            .SqlQuery<int>(FormattableStringFactory.Create(countSql, args.ToArray()))
            .FirstAsync(ct);

        var listSql = $@"
SELECT p.* FROM blog.posts p {where}
ORDER BY ts_rank(p.search_vector, websearch_to_tsquery('english', {{0}})) DESC,
         similarity(p.title, {{0}}) DESC,
         p.published_at DESC
LIMIT {{{args.Count}}} OFFSET {{{args.Count + 1}}}";
        var listArgs = args.Concat(new object?[] { pageSize, (page - 1) * pageSize }).ToArray();
        var items = await _db.Posts
            .FromSqlRaw(listSql, listArgs)
            .AsNoTracking()
            .ToListAsync(ct);
        return (items, total);
    }

    /// <summary>"Did you mean" title suggestions via pg_trgm similarity (S20).</summary>
    public async Task<IReadOnlyList<string>> SuggestTitlesAsync(string q, int limit, CancellationToken ct = default)
    {
        var term = q.Trim();
        if (term.Length < 3 || term.Length > 200) return Array.Empty<string>();
        limit = Math.Clamp(limit, 1, 10);

        var conn = _db.Database.GetDbConnection();
        var wasOpen = conn.State == ConnectionState.Open;
        if (!wasOpen) await conn.OpenAsync(ct);
        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
SELECT title FROM blog.posts
WHERE status = 'published' AND is_deleted = false AND title % @q
ORDER BY similarity(title, @q) DESC
LIMIT @lim";
            var pTerm = cmd.CreateParameter(); pTerm.ParameterName = "q"; pTerm.Value = term;
            cmd.Parameters.Add(pTerm);
            var pLim = cmd.CreateParameter(); pLim.ParameterName = "lim"; pLim.Value = limit;
            cmd.Parameters.Add(pLim);

            var list = new List<string>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) list.Add(reader.GetString(0));
            return list;
        }
        finally
        {
            if (!wasOpen) await conn.CloseAsync();
        }
    }

    /// <summary>Public article by slug — published only. Includes author member + TOC headings.</summary>
    public async Task<(Post Post, BlogMember? Author, IReadOnlyList<HeadingItem> Toc)?> GetPublishedBySlugAsync(
        string slug, CancellationToken ct = default)
    {
        var post = await _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Slug == slug && p.Status == PostStatus.Published && !p.IsDeleted, ct);
        if (post is null) return null;

        var author = await _db.BlogMembers.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == post.AuthorId, ct);

        return (post, author, ExtractToc(post.BodyHtml));
    }

    /// <summary>Related published posts: same category or shared tags, excluding self (S21).</summary>
    public async Task<IReadOnlyList<Post>> GetRelatedAsync(Guid postId, int limit, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 10);
        var post = await _db.Posts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == postId && p.Status == PostStatus.Published && !p.IsDeleted, ct);
        if (post is null) return Array.Empty<Post>();

        var tagIds = await _db.PostTags.AsNoTracking()
            .Where(pt => pt.PostId == postId)
            .Select(pt => pt.TagId)
            .ToListAsync(ct);

        var query = _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.Status == PostStatus.Published && !p.IsDeleted && p.Id != postId)
            .Where(p => (post.CategoryId != null && p.CategoryId == post.CategoryId)
                     || (tagIds.Count > 0 && p.PostTags.Any(pt => tagIds.Contains(pt.TagId))));

        return await query
            .OrderByDescending(p => p.PublishedAt)
            .Take(limit)
            .ToListAsync(ct);
    }

    /// <summary>Published posts by author username (S21 author page).</summary>
    public async Task<(BlogMember? Author, IReadOnlyList<Post> Items, int Total)> ListByAuthorUsernameAsync(
        string username, int page, int pageSize, CancellationToken ct = default)
    {
        var member = await _db.BlogMembers.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Username == username, ct);
        if (member is null) return (null, Array.Empty<Post>(), 0);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.AuthorId == member.Id && p.Status == PostStatus.Published && !p.IsDeleted);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.PublishedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (member, items, total);
    }

    /// <summary>Extract h2/h3 headings for the table of contents.</summary>
    public static IReadOnlyList<HeadingItem> ExtractToc(string? bodyHtml)
    {
        var items = new List<HeadingItem>();
        if (string.IsNullOrWhiteSpace(bodyHtml)) return items;

        var matches = System.Text.RegularExpressions.Regex.Matches(
            bodyHtml, @"<h([23])[^>]*>(.*?)</h\1>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
            | System.Text.RegularExpressions.RegexOptions.Singleline);

        foreach (System.Text.RegularExpressions.Match m in matches)
        {
            var level = int.Parse(m.Groups[1].Value);
            var text = System.Text.RegularExpressions.Regex.Replace(m.Groups[2].Value, "<[^>]+>", "");
            text = System.Net.WebUtility.HtmlDecode(text).Trim();
            if (!string.IsNullOrEmpty(text))
            {
                items.Add(new HeadingItem(level, text));
            }
        }
        return items;
    }

    /// <summary>TOC entry: heading level (2|3) + text.</summary>
    public sealed record HeadingItem(int Level, string Text);

    // ---- helpers ----

    /// <summary>
    /// Push the post to search-service after a committed mutation.
    /// Payload contract consumed by search-service BlogIndexingAdapter.
    /// </summary>
    private async Task PublishSearchIndexAsync(Post post, string operation, CancellationToken ct)
    {
        if (_searchIndex is null) return;

        if (operation == "delete")
        {
            await _searchIndex.PublishAsync("delete", "post", post.Id, null, ct);
            return;
        }

        var categoryName = post.CategoryId is null ? null
            : await _db.Categories.Where(c => c.Id == post.CategoryId)
                .Select(c => c.Name).FirstOrDefaultAsync(ct);
        var tagNames = await _db.PostTags
            .Where(pt => pt.PostId == post.Id)
            .Join(_db.Tags, pt => pt.TagId, t => t.Id, (pt, t) => t.Name)
            .ToListAsync(ct);

        await _searchIndex.PublishAsync(operation, "post", post.Id, new
        {
            id = post.Id,
            title = post.Title,
            excerpt = post.Excerpt,
            content = post.BodyText ?? post.BodyHtml,
            slug = post.Slug,
            category = categoryName ?? "blog",
            tags = tagNames,
            publishedAt = post.PublishedAt ?? post.CreatedAt,
            updatedAt = post.UpdatedAt ?? post.CreatedAt,
            visibility = post.Status == PostStatus.Published ? "public" : "private",
            popularityScore = post.ViewCount + post.LikeCount * 2 + post.CommentCount * 3,
            author = post.AuthorId.ToString()
        }, ct);
    }

    private void ApplyComputedFields(Post post)
    {
        post.BodyText = _sanitizer.ExtractText(post.BodyHtml);
        var words = (post.BodyText ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        post.WordCount = words;
        post.ReadMinutes = Math.Max(1, (int)Math.Ceiling(words / (double)WordsPerMinute));
    }

    /// <summary>Append an immutable snapshot of the post's editable content (S08).</summary>
    private async Task SnapshotVersionAsync(Post post, string actor, string? changeSummary, Guid? jobId, CancellationToken ct)
    {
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
            Actor = actor,
            ChangeSummary = changeSummary,
            JobId = jobId,
            CreatedAt = DateTime.UtcNow
        });
    }

    /// <summary>List version snapshots for a post (owner/admin).</summary>
    public async Task<IReadOnlyList<PostVersion>> ListVersionsAsync(Guid postId, CancellationToken ct = default)
        => await _db.PostVersions.AsNoTracking()
            .Where(v => v.PostId == postId)
            .OrderByDescending(v => v.VersionNumber)
            .ToListAsync(ct);

    /// <summary>
    /// Restore a post's content from a version snapshot. The current state is
    /// itself snapshotted first so restore is reversible. Returns null when the
    /// post or version does not exist.
    /// </summary>
    public async Task<Post?> RestoreVersionAsync(
        Guid postId, int versionNumber, Guid authorId, bool isAdmin, CancellationToken ct = default)
    {
        var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId && !p.IsDeleted, ct);
        if (post is null) return null;
        if (post.AuthorId != authorId && !isAdmin) return null;

        var version = await _db.PostVersions
            .FirstOrDefaultAsync(v => v.PostId == postId && v.VersionNumber == versionNumber, ct);
        if (version is null) return null;

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            // Snapshot current state before overwriting — restore stays reversible.
            await SnapshotVersionAsync(post, "user", $"Pre-restore snapshot before v{versionNumber}", null, ct);

            post.Title = version.Title;
            post.BodyHtml = version.BodyHtml;
            post.BodyMarkdown = version.BodyMarkdown;
            post.Excerpt = version.Excerpt;
            ApplyComputedFields(post);
            post.UpdatedAt = DateTime.UtcNow;
        post.Version += 1;

            await _db.SaveChangesAsync(ct);
            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.post.updated", "blog.post.updated",
                new { postId = post.Id, authorId = post.AuthorId, title = post.Title, slug = post.Slug, status = post.Status, restoredFromVersion = versionNumber },
                ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        await PublishSearchIndexAsync(post, "update", ct);
        return post;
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
