// File: BlogService.Domain/Entities/Collections.cs
// layer:    Domain / Entities
// purpose:  User collections + reading history (S25).

namespace BlogService.Domain.Entities;

/// <summary>User-curated collection of posts.</summary>
public sealed class Collection
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsPublic { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>Post membership in a collection. PK (collection_id, post_id).</summary>
public sealed class CollectionItem
{
    public Guid CollectionId { get; set; }
    public Guid PostId { get; set; }
    public DateTime AddedAt { get; set; }
}

/// <summary>Per-user reading history — one row per (user, post), last_read updated.</summary>
public sealed class ReadingHistory
{
    public Guid UserId { get; set; }
    public Guid PostId { get; set; }
    public DateTime FirstReadAt { get; set; }
    public DateTime LastReadAt { get; set; }
    public int ReadCount { get; set; }
    /// <summary>Reading progress 0-100 reported by the client (S25).</summary>
    public int Progress { get; set; }
}
