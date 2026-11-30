// File: BlogService.Domain/Entities/Engagement.cs
// layer:    Domain / Entities
// purpose:  Reactions, bookmarks, follows (S22).

namespace BlogService.Domain.Entities;

/// <summary>Post reaction: one row per (post, user); type like|dislike|love|helpful|not_helpful.</summary>
/// Mutual exclusivity pairs: like↔dislike, helpful↔not_helpful (enforced in service).</summary>
public sealed class PostReaction
{
    public Guid PostId { get; set; }
    public Guid UserId { get; set; }
    public string Type { get; set; } = "like";
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>Comment reaction: one row per (comment, user); type like|dislike.</summary>
public sealed class CommentReaction
{
    public Guid CommentId { get; set; }
    public Guid UserId { get; set; }
    public string Type { get; set; } = "like"; // like | dislike
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>Post share record — one row per share action (S22/S24).</summary>
public sealed class Share
{
    public Guid Id { get; set; }
    public Guid PostId { get; set; }
    public Guid? UserId { get; set; }          // null = anonymous share
    public string Platform { get; set; } = "link"; // link | twitter | facebook | linkedin | copy
    public DateTime CreatedAt { get; set; }
}

/// <summary>User bookmark of a post. PK (user_id, post_id).</summary>
public sealed class Bookmark
{
    public Guid UserId { get; set; }
    public Guid PostId { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>User follows another user (blog member). PK (follower, followee).</summary>
public sealed class Follow
{
    public Guid FollowerId { get; set; }
    public Guid FolloweeId { get; set; }
    public DateTime CreatedAt { get; set; }
}
