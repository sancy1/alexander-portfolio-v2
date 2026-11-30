// filepath: BlogService.Domain/Entities/BlogMember.cs
// layer:    Domain / Entities
// purpose:  Auth user projection + blog profile (blog.blog_members)
// spec:     BLOG_SCHEMA_MERGED.md section 4.1 — synced from auth-service events;
//           blog never queries public.* (no cross-schema FK, logical ref only)

namespace BlogService.Domain.Entities;

/// <summary>
/// Local projection of an auth-service user plus blog-side profile fields.
/// Synced exclusively through inbound auth events (social.user.*, user.*).
/// Id equals the auth user id — a logical reference, never a foreign key.
/// </summary>
public sealed class BlogMember
{
    /// <summary>Primary key. Equals the auth user id (logical ref, no FK).</summary>
    public Guid Id { get; set; }

    /// <summary>Unique username. Derived from auth payload or email when absent.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Lowercase username for case-insensitive lookup. Unique.</summary>
    public string NormalizedUsername { get; set; } = string.Empty;

    /// <summary>Cached email for display only — never authoritative.</summary>
    public string? Email { get; set; }

    /// <summary>Avatar image URL.</summary>
    public string? AvatarUrl { get; set; }

    /// <summary>Public display name.</summary>
    public string? DisplayName { get; set; }

    /// <summary>Short bio shown on the member profile.</summary>
    public string? Bio { get; set; }

    /// <summary>Personal website URL.</summary>
    public string? Website { get; set; }

    /// <summary>reader / author / admin — mirrors the JWT role claim.</summary>
    public string Role { get; set; } = "reader";

    /// <summary>active / suspended / deleted.</summary>
    public string Status { get; set; } = "active";

    /// <summary>True when the member may publish posts.</summary>
    public bool IsAuthor { get; set; }

    /// <summary>True when the member may moderate content (S24).</summary>
    public bool IsModerator { get; set; }

    /// <summary>Last auth-event sync timestamp.</summary>
    public DateTime SyncedAt { get; set; }

    /// <summary>Auth provider: google / github / email / etc.</summary>
    public string? AuthProvider { get; set; }

    /// <summary>When the projection row was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When the projection row was last updated. Null until first update.</summary>
    public DateTime? UpdatedAt { get; set; }
}
