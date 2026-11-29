// File: BlogService.Infrastructure/Services/CommentService.cs
// layer:    Infrastructure / Services
// purpose:  Threaded comments (S23) — sanitized HTML, depth limit, soft delete,
//           counter maintenance on posts.comment_count.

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

    private readonly AppDbContext _db;
    private readonly IContentSanitizer _sanitizer;
    private readonly IOutboxEmitter _outbox;

    public CommentService(AppDbContext db, IContentSanitizer sanitizer, IOutboxEmitter outbox)
    {
        _db = db;
        _sanitizer = sanitizer;
        _outbox = outbox;
    }

    /// <summary>List visible comments for a published post, threaded (2 levels deep).</summary>
    public async Task<IReadOnlyList<Comment>> ListForPostAsync(Guid postId, CancellationToken ct = default)
        => await _db.Comments.AsNoTracking()
            .Where(c => c.PostId == postId && c.Status == "visible")
            .OrderBy(c => c.CreatedAt)
            .ToListAsync(ct);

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
        var comment = new Comment
        {
            PostId = postId,
            AuthorId = authorId,
            ParentId = parentId,
            BodyHtml = sanitized,
            BodyText = _sanitizer.ExtractText(sanitized),
            Status = "visible",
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
                new { commentId = comment.Id, postId, commenterId = authorId, parentId }, ct: ct);
        }
        return comment;
    }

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
