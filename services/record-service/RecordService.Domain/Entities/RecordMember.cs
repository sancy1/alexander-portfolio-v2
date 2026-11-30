// File: RecordService.Domain/Entities/RecordMember.cs
// layer:    Domain / Entities
// purpose:  Auth user projection + community-record profile fields (record.record_members)
// spec:     auth-service is the single source of truth for identity/profile fields;
//           this row is a read-optimized projection synced via auth outbox events.

namespace RecordService.Domain.Entities;

/// <summary>
/// Local projection of an auth-service social user plus community-record fields.
/// Synced exclusively through inbound auth events (social.user.*). Id equals the
/// auth user id — a logical reference, never a foreign key.
/// </summary>
public sealed class RecordMember
{
    /// <summary>Primary key. Equals the auth user id (logical ref, no FK).</summary>
    public Guid Id { get; set; }

    /// <summary>Public URL slug for /u/{username}. Unique, lowercase.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Lowercase username for case-insensitive lookup. Unique.</summary>
    public string NormalizedUsername { get; set; } = string.Empty;

    /// <summary>Cached email for display only — never authoritative.</summary>
    public string? Email { get; set; }

    /// <summary>Public contact email shown on the record Contact page.</summary>
    public string? ContactEmail { get; set; }

    /// <summary>Avatar image URL.</summary>
    public string? AvatarUrl { get; set; }

    /// <summary>Public display name.</summary>
    public string? DisplayName { get; set; }

    /// <summary>Full legal name (auth profile field).</summary>
    public string? FullName { get; set; }

    /// <summary>Job title / current role.</summary>
    public string? JobTitle { get; set; }

    /// <summary>One-line headline under the display name.</summary>
    public string? Headline { get; set; }

    /// <summary>Short tagline.</summary>
    public string? Tagline { get; set; }

    /// <summary>Long bio (up to ~5000 chars).</summary>
    public string? Bio { get; set; }

    /// <summary>Phone (private-ish; only surfaced if member chooses).</summary>
    public string? Phone { get; set; }

    /// <summary>Location string, e.g. "Lagos, Nigeria".</summary>
    public string? Location { get; set; }

    /// <summary>Personal website URL (HTTPS).</summary>
    public string? Website { get; set; }

    /// <summary>Social handles JSON: { twitter, linkedin, github, instagram, ... }.</summary>
    public string? SocialLinks { get; set; }

    /// <summary>True when the member signals "open to opportunities".</summary>
    public bool IsAvailable { get; set; }

    /// <summary>reader / author / admin — mirrors the JWT role claim.</summary>
    public string Role { get; set; } = "reader";

    /// <summary>active / suspended / deleted.</summary>
    public string Status { get; set; } = "active";

    /// <summary>Last auth-event sync timestamp.</summary>
    public DateTime SyncedAt { get; set; }

    /// <summary>Auth provider: google / github / email / etc.</summary>
    public string? AuthProvider { get; set; }

    /// <summary>Content schema version for the portfolio payload (E0.2).</summary>
    public int ContentVersion { get; set; } = 1;

    /// <summary>When the projection row was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When the projection row was last updated. Null until first update.</summary>
    public DateTime? UpdatedAt { get; set; }
}
