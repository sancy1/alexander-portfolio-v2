// File: BlogService.Domain/Entities/Taxonomy.cs
// layer:    Domain / Entities
// purpose:  categories, tags, post_tags (blog schema, section 4.2)
// spec:     BLOG_SCHEMA_MERGED.md section 4.2 — single category_id on posts (C21)

namespace BlogService.Domain.Entities;

/// <summary>Blog category. post_count is app-maintained.</summary>
public sealed class Category
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Icon { get; set; }
    public string? Accent { get; set; }
    public int SortOrder { get; set; }
    public int PostCount { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>Blog tag. normalized_name unique; post_count app-maintained.</summary>
public sealed class Tag
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public int PostCount { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>Many-to-many join: post ↔ tag. PK (post_id, tag_id).</summary>
public sealed class PostTag
{
    public Guid PostId { get; set; }
    public Guid TagId { get; set; }
    public Post? Post { get; set; }
    public Tag? Tag { get; set; }
}
