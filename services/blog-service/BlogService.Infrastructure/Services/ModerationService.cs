// File: BlogService.Infrastructure/Services/ModerationService.cs
// layer:    Infrastructure / Services
// purpose:  Moderation actions, blocked users, mod queue (S24 completion).

using BlogService.Application.Interfaces.Messaging;
using BlogService.Domain.Entities;
using BlogService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BlogService.Infrastructure.Services;

/// <summary>
/// Moderation operations for admins and blog moderators (blog_members.is_moderator).
/// Every action is recorded in blog.moderation_actions for audit.
/// </summary>
public sealed class ModerationService
{
    private readonly AppDbContext _db;
    private readonly IOutboxEmitter _outbox;

    public ModerationService(AppDbContext db, IOutboxEmitter outbox)
    {
        _db = db;
        _outbox = outbox;
    }

    /// <summary>True when the actor is admin or a blog moderator.</summary>
    public async Task<bool> IsModeratorAsync(Guid actorId, bool isAdmin, CancellationToken ct = default)
    {
        if (isAdmin) return true;
        return await _db.BlogMembers.AsNoTracking()
            .AnyAsync(m => m.Id == actorId && m.IsModerator && m.Status == "active", ct);
    }

    // ---- moderation actions ----

    /// <summary>
    /// Apply a moderation action to a post or comment.
    /// post actions: remove (archive), restore (republish), hide/unhide (comment status).
    /// Returns null when target missing or action invalid.
    /// </summary>
    public async Task<ModerationAction?> ActOnContentAsync(
        string targetType, Guid targetId, string action, Guid moderatorId,
        string? reason, CancellationToken ct = default)
    {
        if (targetType is not ("post" or "comment")) return null;
        if (action is not ("remove" or "restore" or "hide" or "unhide" or "warn")) return null;
        if (action == "warn")
        {
            // Record-only action — no state change.
            var warnRecord = new ModerationAction
            {
                TargetType = targetType, TargetId = targetId, Action = action,
                ModeratorId = moderatorId, Reason = reason, CreatedAt = DateTime.UtcNow
            };
            _db.ModerationActions.Add(warnRecord);
            await _db.SaveChangesAsync(ct);
            return warnRecord;
        }

        if (targetType == "post")
        {
            var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == targetId, ct);
            if (post is null) return null;
            switch (action)
            {
                case "remove":
                    if (post.Status == PostStatus.Published)
                    {
                        post.Status = PostStatus.Archived;
                        post.UpdatedAt = DateTime.UtcNow;
                    }
                    break;
                case "restore":
                    if (post.Status == PostStatus.Archived && !post.IsDeleted)
                    {
                        post.Status = PostStatus.Published;
                        post.PublishedAt ??= DateTime.UtcNow;
                        post.UpdatedAt = DateTime.UtcNow;
                    }
                    break;
            }
        }
        else
        {
            var comment = await _db.Comments.FirstOrDefaultAsync(c => c.Id == targetId, ct);
            if (comment is null) return null;
            switch (action)
            {
                case "hide": comment.Status = "hidden"; break;
                case "unhide": if (comment.Status == "hidden") comment.Status = "visible"; break;
                case "remove": comment.Status = "deleted"; comment.DeletedAt = DateTime.UtcNow; break;
                case "restore": if (comment.Status == "deleted") comment.Status = "visible"; break;
            }
            comment.UpdatedAt = DateTime.UtcNow;
        }

        var record = new ModerationAction
        {
            TargetType = targetType, TargetId = targetId, Action = action,
            ModeratorId = moderatorId, Reason = reason, CreatedAt = DateTime.UtcNow
        };
        _db.ModerationActions.Add(record);
        await _db.SaveChangesAsync(ct);
        return record;
    }

    /// <summary>Suspend or unsuspend a user (blog_members.status). Emits outbox event.</summary>
    public async Task<bool> SetUserStatusAsync(
        Guid userId, string action, Guid moderatorId, string? reason, CancellationToken ct = default)
    {
        if (action is not ("suspend" or "unsuspend" or "warn")) return false;
        var member = await _db.BlogMembers.FirstOrDefaultAsync(m => m.Id == userId, ct);
        if (member is null) return false;

        if (action == "warn")
        {
            _db.ModerationActions.Add(new ModerationAction
            {
                TargetType = "user", TargetId = userId, Action = action,
                ModeratorId = moderatorId, Reason = reason, CreatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(ct);
            return true;
        }

        member.Status = action == "suspend" ? "suspended" : "active";
        member.UpdatedAt = DateTime.UtcNow;

        _db.ModerationActions.Add(new ModerationAction
        {
            TargetType = "user", TargetId = userId, Action = action,
            ModeratorId = moderatorId, Reason = reason, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);

        await _outbox.EmitAsync(
            userId, "user",
            action == "suspend" ? "blog.user.suspended" : "blog.user.unsuspended",
            action == "suspend" ? "blog.user.suspended" : "blog.user.unsuspended",
            new { userId, moderatorId, reason }, ct: ct);
        return true;
    }

    /// <summary>Moderation queue: open reports + hidden comments + recent actions.</summary>
    public async Task<object> GetQueueAsync(int limit, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 100);
        var reports = await _db.Reports.AsNoTracking()
            .Where(r => r.Status == "open")
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);
        var hiddenComments = await _db.Comments.AsNoTracking()
            .Where(c => c.Status == "hidden")
            .OrderByDescending(c => c.UpdatedAt ?? c.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);
        var actions = await _db.ModerationActions.AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);
        return new { reports, hiddenComments, actions };
    }

    // ---- blocked users (S24) ----

    /// <summary>Block another user. Returns false on self-block or missing member.</summary>
    public async Task<bool> BlockAsync(Guid blockerId, Guid blockedId, CancellationToken ct = default)
    {
        if (blockerId == blockedId) return false;
        var exists = await _db.BlogMembers.AsNoTracking()
            .AnyAsync(m => m.Id == blockedId, ct);
        if (!exists) return false;
        if (await _db.BlockedUsers.FindAsync([blockerId, blockedId], ct) is not null) return true;
        _db.BlockedUsers.Add(new BlockedUser { BlockerId = blockerId, BlockedId = blockedId, CreatedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> UnblockAsync(Guid blockerId, Guid blockedId, CancellationToken ct = default)
    {
        var row = await _db.BlockedUsers.FindAsync([blockerId, blockedId], ct);
        if (row is null) return false;
        _db.BlockedUsers.Remove(row);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<Guid>> ListBlockedAsync(Guid blockerId, CancellationToken ct = default)
        => await _db.BlockedUsers.AsNoTracking()
            .Where(b => b.BlockerId == blockerId)
            .Select(b => b.BlockedId)
            .ToListAsync(ct);

    /// <summary>Ids the actor has blocked — used to filter comment lists.</summary>
    public async Task<HashSet<Guid>> BlockedIdsAsync(Guid userId, CancellationToken ct = default)
        => (await _db.BlockedUsers.AsNoTracking()
            .Where(b => b.BlockerId == userId)
            .Select(b => b.BlockedId)
            .ToListAsync(ct)).ToHashSet();
}
