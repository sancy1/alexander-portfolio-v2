// File: BlogService.Infrastructure/Services/EngagementService.cs
// layer:    Infrastructure / Services
// purpose:  Reactions, bookmarks, follows (S22). One row per (post,user);
//           counters on posts updated atomically in the same transaction.

using BlogService.Application.Interfaces.Messaging;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BlogService.Infrastructure.Services;

public sealed class EngagementService
{
    private readonly AppDbContext _db;
    private readonly IOutboxEmitter _outbox;

    public EngagementService(AppDbContext db, IOutboxEmitter outbox)
    {
        _db = db;
        _outbox = outbox;
    }

    // ---- reactions ----

    /// <summary>Allowed post reaction types (S22): like|dislike|love|helpful|not_helpful.</summary>
    private static readonly HashSet<string> PostReactionTypes = new(StringComparer.Ordinal)
    {
        "like", "dislike", "love", "helpful", "not_helpful"
    };

    /// <summary>Set or swap a reaction. Returns (likeCount, dislikeCount, myReaction).</summary>
    public async Task<(int Likes, int Dislikes, string? Mine)?> ReactAsync(
        Guid postId, Guid userId, string type, CancellationToken ct = default)
    {
        if (!PostReactionTypes.Contains(type)) return null;

        var post = await _db.Posts.FirstOrDefaultAsync(
            p => p.Id == postId && p.Status == PostStatus.Published && !p.IsDeleted, ct);
        if (post is null) return null;

        var existing = await _db.PostReactions.FindAsync([postId, userId], ct);
        var oldType = existing?.Type;

        if (oldType == type)
        {
            // toggle off
            _db.PostReactions.Remove(existing!);
            await AdjustCountersAsync(postId, oldType, -1, ct);
        }
        else
        {
            if (existing is null)
            {
                _db.PostReactions.Add(new PostReaction
                {
                    PostId = postId, UserId = userId, Type = type, CreatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.Type = type;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            if (oldType is not null) await AdjustCountersAsync(postId, oldType, -1, ct);
            await AdjustCountersAsync(postId, type, +1, ct);
        }

        await _db.SaveChangesAsync(ct);
        var mine = oldType == type ? null : type;
        if (mine is not null)
        {
            var postMeta = new { postId, postTitle = post.Title, postSlug = post.Slug, type = mine };
            // Recipient-side: author's timeline shows the incoming reaction.
            if (post.AuthorId != userId)
            {
                await _outbox.EmitAsync(
                    post.AuthorId, "user", "blog.post.reaction", "blog.post.reaction",
                    new { postId, postTitle = post.Title, postSlug = post.Slug, reactorId = userId, type = mine }, ct: ct);
            }
            // Actor-side: reactor's own timeline shows their action.
            await _outbox.EmitAsync(
                userId, "user", "blog.post.reacted", "blog.post.reacted",
                postMeta, ct: ct);
        }
        var counts = await _db.Posts.AsNoTracking()
            .Where(p => p.Id == postId)
            .Select(p => new { p.LikeCount, p.DislikeCount })
            .FirstAsync(ct);
        return (counts.LikeCount, counts.DislikeCount, mine);
    }

    private async Task AdjustCountersAsync(Guid postId, string type, int delta, CancellationToken ct)
    {
        // Only like/dislike have dedicated counter columns; love/helpful/not_helpful
        // are tracked in post_reactions and surfaced via analytics events.
        var col = type switch
        {
            "like" => "like_count",
            "dislike" => "dislike_count",
            _ => null,
        };
        if (col is null) return;
        await _db.Database.ExecuteSqlAsync(
            $"UPDATE blog.posts SET {col} = GREATEST(0, {col} + {delta}) WHERE id = {postId}", ct);
    }

    // ---- comment reactions (S23) ----

    /// <summary>Set/swap/remove a like|dislike on a visible comment. Returns (likeCount, mine).</summary>
    public async Task<(int Likes, string? Mine)?> ReactCommentAsync(
        Guid commentId, Guid userId, string type, CancellationToken ct = default)
    {
        if (type is not ("like" or "dislike")) return null;

        var comment = await _db.Comments.FirstOrDefaultAsync(
            c => c.Id == commentId && c.Status == "visible", ct);
        if (comment is null) return null;

        var existing = await _db.CommentReactions.FindAsync([commentId, userId], ct);
        var oldType = existing?.Type;

        if (oldType == type)
        {
            _db.CommentReactions.Remove(existing!);
            if (type == "like")
                await _db.Database.ExecuteSqlAsync(
                    $"UPDATE blog.comments SET like_count = GREATEST(0, like_count - 1) WHERE id = {commentId}", ct);
        }
        else
        {
            if (existing is null)
            {
                _db.CommentReactions.Add(new CommentReaction
                {
                    CommentId = commentId, UserId = userId, Type = type, CreatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.Type = type;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            if (oldType == "like")
                await _db.Database.ExecuteSqlAsync(
                    $"UPDATE blog.comments SET like_count = GREATEST(0, like_count - 1) WHERE id = {commentId}", ct);
            if (type == "like")
                await _db.Database.ExecuteSqlAsync(
                    $"UPDATE blog.comments SET like_count = like_count + 1 WHERE id = {commentId}", ct);
        }

        await _db.SaveChangesAsync(ct);
        var mine = oldType == type ? null : type;
        var likes = await _db.Comments.AsNoTracking()
            .Where(c => c.Id == commentId).Select(c => c.LikeCount).FirstAsync(ct);
        return (likes, mine);
    }

    // ---- shares (S22/S24) ----

    /// <summary>Record a share of a published post. Returns false when post missing.</summary>
    public async Task<bool> SharePostAsync(
        Guid postId, Guid? userId, string platform, CancellationToken ct = default)
    {
        platform = platform.Trim().ToLowerInvariant();
        if (platform is not ("link" or "twitter" or "facebook" or "linkedin" or "copy")) return false;

        var post = await _db.Posts.FirstOrDefaultAsync(
            p => p.Id == postId && p.Status == PostStatus.Published && !p.IsDeleted, ct);
        if (post is null) return false;

        _db.Shares.Add(new Share
        {
            PostId = postId, UserId = userId, Platform = platform, CreatedAt = DateTime.UtcNow
        });
        await _db.Database.ExecuteSqlAsync(
            $"UPDATE blog.posts SET share_count = share_count + 1 WHERE id = {postId}", ct);
        await _db.SaveChangesAsync(ct);

        if (post.AuthorId != userId && userId is not null)
        {
            await _outbox.EmitAsync(
                post.AuthorId, "user", "blog.post.shared", "blog.post.shared",
                new { postId, postTitle = post.Title, postSlug = post.Slug, sharerId = userId, platform }, ct: ct);
        }
        // Actor-side: sharer's own timeline.
        if (userId is not null)
        {
            await _outbox.EmitAsync(
                userId.Value, "user", "blog.post.share", "blog.post.share",
                new { postId, postTitle = post.Title, postSlug = post.Slug, platform }, ct: ct);
        }
        return true;
    }

    // ---- bookmarks ----

    /// <summary>Toggle bookmark. Returns new state.</summary>
    public async Task<bool?> ToggleBookmarkAsync(Guid postId, Guid userId, CancellationToken ct = default)
    {
        var post = await _db.Posts.FirstOrDefaultAsync(
            p => p.Id == postId && p.Status == PostStatus.Published && !p.IsDeleted, ct);
        if (post is null) return null;

        var existing = await _db.Bookmarks.FindAsync([userId, postId], ct);
        bool nowBookmarked;
        if (existing is null)
        {
            _db.Bookmarks.Add(new Bookmark { UserId = userId, PostId = postId, CreatedAt = DateTime.UtcNow });
            await _db.Database.ExecuteSqlAsync(
                $"UPDATE blog.posts SET bookmark_count = bookmark_count + 1 WHERE id = {postId}", ct);
            nowBookmarked = true;
            await _outbox.EmitAsync(
                userId, "user", "blog.post.bookmarked", "blog.post.bookmarked",
                new { postId, postTitle = post.Title, postSlug = post.Slug }, ct: ct);
        }
        else
        {
            _db.Bookmarks.Remove(existing);
            await _db.Database.ExecuteSqlAsync(
                $"UPDATE blog.posts SET bookmark_count = GREATEST(0, bookmark_count - 1) WHERE id = {postId}", ct);
            nowBookmarked = false;
        }
        await _db.SaveChangesAsync(ct);
        return nowBookmarked;
    }

    /// <summary>List the caller's bookmarked posts (published only).</summary>
    public async Task<(IReadOnlyList<Post> Items, int Total)> ListBookmarksAsync(
        Guid userId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.Status == PostStatus.Published && !p.IsDeleted
                     && _db.Bookmarks.Any(b => b.UserId == userId && b.PostId == p.Id));
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.PublishedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    // ---- follows ----

    /// <summary>Toggle follow. Returns new state; null if target missing/self.</summary>
    public async Task<bool?> ToggleFollowAsync(Guid followerId, Guid followeeId, CancellationToken ct = default)
    {
        if (followerId == followeeId) return null;
        var target = await _db.BlogMembers.AsNoTracking()
            .AnyAsync(m => m.Id == followeeId, ct);
        if (!target) return null;

        var existing = await _db.Follows.FindAsync([followerId, followeeId], ct);
        if (existing is null)
        {
            _db.Follows.Add(new Follow { FollowerId = followerId, FolloweeId = followeeId, CreatedAt = DateTime.UtcNow });
            await _db.SaveChangesAsync(ct);
            await _outbox.EmitAsync(
                followeeId, "user", "blog.user.followed", "blog.user.followed",
                new { followerId, followeeId }, ct: ct);
            // Actor-side: follower's own timeline.
            await _outbox.EmitAsync(
                followerId, "user", "blog.user.follow", "blog.user.follow",
                new { followeeId }, ct: ct);
            return true;
        }
        _db.Follows.Remove(existing);
        await _db.SaveChangesAsync(ct);
        return false;
    }

    /// <summary>Published posts from authors the user follows (S22 feed).</summary>
    public async Task<(IReadOnlyList<Post> Items, int Total)> ListFollowingFeedAsync(
        Guid userId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.Status == PostStatus.Published && !p.IsDeleted
                     && _db.Follows.Any(f => f.FollowerId == userId && f.FolloweeId == p.AuthorId));
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.PublishedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }
}
