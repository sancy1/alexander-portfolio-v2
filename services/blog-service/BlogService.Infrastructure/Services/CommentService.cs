// File: BlogService.Infrastructure/Services/CommentService.cs
// layer:    Infrastructure / Services
// purpose:  Threaded comments (S23) — sanitized HTML, depth limit, soft delete,
//           counter maintenance on posts.comment_count.

using System.Runtime.CompilerServices;
using BlogService.Application.Interfaces;
using BlogService.Application.Interfaces.Messaging;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BlogService.Infrastructure.Services;

public sealed class CommentService
{
    private const int MaxDepth = 3;
    private const int MaxBodyLength = 5000;
    private const int MaxCommentsPerHour = 10;
    private const double SpamSimilarityThreshold = 0.85;

    private readonly AppDbContext _db;
    private readonly IContentSanitizer _sanitizer;
    private readonly IOutboxEmitter _outbox;

    public CommentService(AppDbContext db, IContentSanitizer sanitizer, IOutboxEmitter outbox)
    {
        _db = db;
        _sanitizer = sanitizer;
        _outbox = outbox;
    }

    /// <summary>List visible comments for a published post — pinned first, then chronological (S23).</summary>
    public async Task<IReadOnlyList<Comment>> ListForPostAsync(Guid postId, CancellationToken ct = default)
        => await _db.Comments.AsNoTracking()
            .Where(c => c.PostId == postId && c.Status == "visible")
            .OrderByDescending(c => c.IsPinned)
            .ThenBy(c => c.CreatedAt)
            .ToListAsync(ct);

    /// <summary>Full-text + trigram search over visible comments (S20/S23).</summary>
    public async Task<(IReadOnlyList<Comment> Items, int Total)?> SearchAsync(
        string q, Guid? postId, int page, int pageSize, CancellationToken ct = default)
    {
        var term = q.Trim();
        if (term.Length == 0 || term.Length > 200) return null;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var where = @"
WHERE c.status = 'visible'
  AND (c.search_vector @@ websearch_to_tsquery('english', {0})
       OR c.body_text % {0})";
        var args = new List<object?> { term };
        if (postId is not null)
        {
            where += $" AND c.post_id = {{{args.Count}}}";
            args.Add(postId.Value);
        }

        var countSql = $"SELECT COUNT(*)::int FROM blog.comments c {where}";
        var total = await _db.Database
            .SqlQuery<int>(FormattableStringFactory.Create(countSql, args.ToArray()))
            .FirstAsync(ct);

        var listSql = $@"
SELECT c.* FROM blog.comments c {where}
ORDER BY ts_rank(c.search_vector, websearch_to_tsquery('english', {{0}})) DESC,
         c.created_at DESC
LIMIT {{{args.Count}}} OFFSET {{{args.Count + 1}}}";
        var listArgs = args.Concat(new object?[] { pageSize, (page - 1) * pageSize }).ToArray();
        var items = await _db.Comments
            .FromSqlRaw(listSql, listArgs)
            .AsNoTracking()
            .ToListAsync(ct);
        return (items, total);
    }

    /// <summary>Add a comment. Returns null when post missing/not published or parent invalid.</summary>
    public async Task<Comment?> AddAsync(Guid postId, Guid authorId, string bodyHtml, Guid? parentId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(bodyHtml) || bodyHtml.Length > MaxBodyLength * 4) return null;

        var post = await _db.Posts.FirstOrDefaultAsync(
            p => p.Id == postId && p.Status == PostStatus.Published && !p.IsDeleted, ct);
        if (post is null) return null;

        var depth = 0;
        if (parentId is not null)
        {
            var parent = await _db.Comments.FirstOrDefaultAsync(
                c => c.Id == parentId && c.PostId == postId && c.Status == "visible", ct);
            if (parent is null) return null;
            depth = await DepthOfAsync(parent, ct) + 1;
            if (depth > MaxDepth) return null;
        }

        var sanitized = _sanitizer.SanitizeHtml(bodyHtml);
        var bodyText = _sanitizer.ExtractText(sanitized);

        // S24 spam rules: velocity + near-duplicate detection → quarantine.
        var spam = await IsSpamAsync(authorId, bodyText, ct);

        var comment = new Comment
        {
            PostId = postId,
            AuthorId = authorId,
            ParentId = parentId,
            BodyHtml = sanitized,
            BodyText = bodyText,
            Status = spam ? "hidden" : "visible",
            CreatedAt = DateTime.UtcNow,
        };
        _db.Comments.Add(comment);
        await _db.Database.ExecuteSqlAsync(
            $"UPDATE blog.posts SET comment_count = comment_count + 1 WHERE id = {postId}", ct);
        await _db.SaveChangesAsync(ct);
        if (post.AuthorId != authorId)
        {
            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.comment.created", "blog.comment.created",
                new { commentId = comment.Id, postId, postTitle = post.Title, postSlug = post.Slug, commenterId = authorId, parentId, quarantined = spam }, ct: ct);
        }
        // Actor-side: commenter's own timeline.
        await _outbox.EmitAsync(
            authorId, "user", "blog.comment.posted", "blog.comment.posted",
            new { commentId = comment.Id, postId, postTitle = post.Title, postSlug = post.Slug, parentId }, ct: ct);
        if (spam)
        {
            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.comment.quarantined", "blog.comment.quarantined",
                new { commentId = comment.Id, postId, commenterId = authorId, reason = "spam_rules" }, ct: ct);
        }
        return comment;
    }

    /// <summary>
    /// Spam heuristics (S24): comment velocity (>10/hour) or near-duplicate
    /// body vs the author's recent comments (Jaccard word overlap).
    /// </summary>
    private async Task<bool> IsSpamAsync(Guid authorId, string bodyText, CancellationToken ct)
    {
        var hourAgo = DateTime.UtcNow.AddHours(-1);
        var recentCount = await _db.Comments.CountAsync(
            c => c.AuthorId == authorId && c.CreatedAt >= hourAgo, ct);
        if (recentCount >= MaxCommentsPerHour) return true;

        var words = WordSet(bodyText);
        if (words.Count < 5) return false;

        var recentBodies = await _db.Comments.AsNoTracking()
            .Where(c => c.AuthorId == authorId && c.Status != "deleted")
            .OrderByDescending(c => c.CreatedAt)
            .Take(20)
            .Select(c => c.BodyText)
            .ToListAsync(ct);

        foreach (var other in recentBodies)
        {
            var otherWords = WordSet(other);
            if (otherWords.Count == 0) continue;
            var intersection = words.Intersect(otherWords).Count();
            var union = words.Union(otherWords).Count();
            if (union > 0 && (double)intersection / union >= SpamSimilarityThreshold) return true;
        }
        return false;
    }

    private static HashSet<string> WordSet(string text)
        => text.ToLowerInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(w => w.Length > 2)
            .ToHashSet(StringComparer.Ordinal);

    private async Task<int> DepthOfAsync(Comment comment, CancellationToken ct)
    {
        var depth = 0;
        var current = comment;
        while (current.ParentId is not null && depth < MaxDepth + 1)
        {
            depth++;
            current = await _db.Comments.AsNoTracking()
                .FirstAsync(c => c.Id == current.ParentId, ct);
        }
        return depth;
    }

    /// <summary>Hide/unhide a comment — post author or admin (S24).</summary>
    public async Task<bool> ModerateAsync(Guid commentId, Guid actorId, bool isAdmin, bool hide, CancellationToken ct = default)
    {
        var comment = await _db.Comments.FirstOrDefaultAsync(c => c.Id == commentId, ct);
        if (comment is null) return false;
        var post = await _db.Posts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == comment.PostId, ct);
        if (post is null) return false;
        if (post.AuthorId != actorId && comment.AuthorId != actorId && !isAdmin) return false;

        comment.Status = hide ? "hidden" : "visible";
        comment.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Edit own comment body (re-sanitized). Returns false when not found/forbidden.</summary>
    public async Task<bool> EditAsync(Guid commentId, Guid userId, string bodyHtml, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(bodyHtml) || bodyHtml.Length > MaxBodyLength * 4) return false;
        var comment = await _db.Comments.FirstOrDefaultAsync(
            c => c.Id == commentId && c.AuthorId == userId && c.Status != "deleted", ct);
        if (comment is null) return false;

        var sanitized = _sanitizer.SanitizeHtml(bodyHtml);
        comment.BodyHtml = sanitized;
        comment.BodyText = _sanitizer.ExtractText(sanitized);
        comment.EditedAt = DateTime.UtcNow;
        comment.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Pin/unpin a comment — post author, admin, or moderator (S23).</summary>
    public async Task<bool> PinAsync(Guid commentId, Guid actorId, bool isAdmin, bool isModerator, bool pin, CancellationToken ct = default)
    {
        var comment = await _db.Comments.FirstOrDefaultAsync(c => c.Id == commentId, ct);
        if (comment is null || comment.Status == "deleted") return false;
        var post = await _db.Posts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == comment.PostId, ct);
        if (post is null) return false;
        if (post.AuthorId != actorId && !isAdmin && !isModerator) return false;

        comment.IsPinned = pin;
        comment.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Soft-delete own comment (or admin). Returns false when not found/forbidden.</summary>
    public async Task<bool> DeleteAsync(Guid commentId, Guid userId, bool isAdmin, CancellationToken ct = default)
    {
        var comment = await _db.Comments.FirstOrDefaultAsync(c => c.Id == commentId, ct);
        if (comment is null || comment.Status == "deleted") return false;
        if (comment.AuthorId != userId && !isAdmin) return false;

        comment.Status = "deleted";
        comment.DeletedAt = DateTime.UtcNow;
        comment.BodyHtml = "";
        comment.BodyText = "";
        await _db.Database.ExecuteSqlAsync(
            $"UPDATE blog.posts SET comment_count = GREATEST(0, comment_count - 1) WHERE id = {comment.PostId}", ct);
        await _db.SaveChangesAsync(ct);
        return true;
    }
}
