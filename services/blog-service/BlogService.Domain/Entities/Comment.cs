// File: BlogService.Domain/Entities/Comment.cs
// layer:    Domain / Entities
// purpose:  Blog comments (S23) — threaded, sanitized, soft-deletable.

namespace BlogService.Domain.Entities;

/// <summary>Comment on a published post. parent_id null = top-level.</summary>
public sealed class Comment
{
    public Guid Id { get; set; }
    public Guid PostId { get; set; }
    public Guid AuthorId { get; set; }
    public Guid? ParentId { get; set; }
    public string BodyHtml { get; set; } = string.Empty;   // sanitized
    public string BodyText { get; set; } = string.Empty;   // plain text for counts/search
    public string Status { get; set; } = "visible";        // visible | hidden | deleted
    public int LikeCount { get; set; }                     // comment_reactions like count (S23)
    public bool IsPinned { get; set; }                     // pinned by post author/mod (S23)
    public DateTime? EditedAt { get; set; }                // last owner edit (S23)
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}
