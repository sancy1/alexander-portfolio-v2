// File: BlogService.Domain/Entities/Post.cs
// layer:    Domain / Entities
// purpose:  Canonical blog post entity (blog.posts)
// spec:     BLOG_SCHEMA_MERGED.md section 4.3 — Dev 1 base, merged

namespace BlogService.Domain.Entities;

/// <summary>
/// A blog post. author_id is a logical reference to blog_members.id (no FK —
/// members are an auth projection). Status transitions are app-enforced via
/// <see cref="PostStatusMachine"/>; deleted is an orthogonal soft-delete.
/// </summary>
public sealed class Post
{
    public Guid Id { get; set; }

    /// <summary>Logical ref to blog_members.id — the author. Never client-supplied.</summary>
    public Guid AuthorId { get; set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>App-generated from title; unique among non-deleted posts.</summary>
    public string Slug { get; set; } = string.Empty;

    public string? Excerpt { get; set; }

    /// <summary>Sanitized HTML only (Ganss.Xss applied on save — S08).</summary>
    public string BodyHtml { get; set; } = string.Empty;

    /// <summary>Source markdown for editor round-trip.</summary>
    public string? BodyMarkdown { get; set; }

    /// <summary>Plain-text extraction of body_html — search index + previews (S08).</summary>
    public string? BodyText { get; set; }

    /// <summary>draft | scheduled | published | archived.</summary>
    public string Status { get; set; } = PostStatus.Draft;

    /// <summary>manual | ai_assisted | autonomous | imported.</summary>
    public string Origin { get; set; } = PostOrigin.Manual;

    /// <summary>Single-select category (C21). FK → categories, SET NULL on delete.</summary>
    public Guid? CategoryId { get; set; }
    public Category? Category { get; set; }

    public string? CoverImageUrl { get; set; }
    public Guid? CoverAssetId { get; set; }
    public string? Badge { get; set; }
    public string? Accent { get; set; }

    // SEO
    public string? MetaTitle { get; set; }
    public string? MetaDescription { get; set; }
    public string? FocusKeyword { get; set; }

    // App-computed on save
    public int WordCount { get; set; }
    public int ReadMinutes { get; set; } = 1;

    public bool Featured { get; set; }

    // Denormalized counters — app-maintained in the same transaction; aggregation job is authority
    public long ViewCount { get; set; }
    public int LikeCount { get; set; }
    public int DislikeCount { get; set; }
    public int CommentCount { get; set; }
    public int ShareCount { get; set; }
    public int BookmarkCount { get; set; }

    public DateTime? PublishedAt { get; set; }
    public DateTime? ScheduledAt { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// Optimistic concurrency token (S08). Incremented on every mutation;
    /// EF includes the original value in the UPDATE WHERE clause, so a
    /// concurrent edit raises DbUpdateConcurrencyException.
    /// </summary>
    public int Version { get; set; } = 1;

    // Soft delete (orthogonal to status)
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedReason { get; set; }
    public DateTime? PermanentDeleteAt { get; set; }

    public ICollection<PostTag> PostTags { get; set; } = new List<PostTag>();
}

/// <summary>Post lifecycle states (CHECK constraint mirror).</summary>
public static class PostStatus
{
    public const string Draft = "draft";
    public const string Scheduled = "scheduled";
    public const string Published = "published";
    public const string Archived = "archived";
}

/// <summary>Post origin values (CHECK constraint mirror).</summary>
public static class PostOrigin
{
    public const string Manual = "manual";
    public const string AiAssisted = "ai_assisted";
    public const string Autonomous = "autonomous";
    public const string Imported = "imported";
}
