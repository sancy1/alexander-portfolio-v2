// File: BlogService.Domain/Entities/PostVersion.cs
// layer:    Domain / Entities
// purpose:  Append-only post content snapshots (blog.post_versions)
// spec:     BLOG_SCHEMA_MERGED.md section 4.3 — autosave + AI assist + manual;
//           UPDATE/DELETE blocked by DB trigger (immutability guard).

namespace BlogService.Domain.Entities;

/// <summary>
/// Immutable snapshot of a post's editable content at a point in time.
/// version_number is app-assigned MAX+1 per post, unique per post.
/// </summary>
public sealed class PostVersion
{
    public Guid Id { get; set; }
    public Guid PostId { get; set; }
    public Post? Post { get; set; }

    /// <summary>App-assigned MAX(version_number)+1 per post. UQ(post_id, version_number).</summary>
    public int VersionNumber { get; set; }

    public string Title { get; set; } = string.Empty;
    public string BodyHtml { get; set; } = string.Empty;
    public string? BodyMarkdown { get; set; }
    public string? Excerpt { get; set; }

    /// <summary>user | ai | system.</summary>
    public string Actor { get; set; } = "user";

    public string? ChangeSummary { get; set; }

    /// <summary>Logical ai-studio job ref when the snapshot came from generation.</summary>
    public Guid? JobId { get; set; }

    public DateTime CreatedAt { get; set; }
}
