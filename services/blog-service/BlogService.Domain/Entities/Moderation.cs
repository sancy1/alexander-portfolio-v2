// File: BlogService.Domain/Entities/Moderation.cs
// layer:    Domain / Entities
// purpose:  Moderation actions, blocked users (S24 completion).

namespace BlogService.Domain.Entities;

/// <summary>Audit record of a moderator action on content or a user (S24).</summary>
public sealed class ModerationAction
{
    public Guid Id { get; set; }
    public string TargetType { get; set; } = "post";   // post | comment | user
    public Guid TargetId { get; set; }
    public string Action { get; set; } = string.Empty; // remove | restore | warn | suspend | unsuspend | hide | unhide
    public Guid ModeratorId { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>User blocks another user — blocked user's comments/posts hidden from blocker.</summary>
public sealed class BlockedUser
{
    public Guid BlockerId { get; set; }
    public Guid BlockedId { get; set; }
    public DateTime CreatedAt { get; set; }
}
