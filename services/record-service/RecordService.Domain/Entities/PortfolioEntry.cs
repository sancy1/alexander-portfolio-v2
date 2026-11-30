// File: RecordService.Domain/Entities/PortfolioEntry.cs
// layer:    Domain / Entities
// purpose:  Universal community-record content unit — one row per entry per section
//           (record.portfolio_entries). Sections: about, projects, interest, resume,
//           experience, technology, awards, certifications, contact, now.

namespace RecordService.Domain.Entities;

/// <summary>
/// A single entry inside a record section. The five core fields mirror the prototype's
/// PortfolioEntry; <see cref="Extra"/> carries section-specific structured data
/// (project details, file attachments, credential links) as jsonb.
/// </summary>
public sealed class PortfolioEntry
{
    public Guid Id { get; set; }

    /// <summary>Owner member id (logical ref to record_members.id, no FK).</summary>
    public Guid MemberId { get; set; }

    /// <summary>Section key: about | projects | interest | resume | experience | technology | awards | certifications | contact | now.</summary>
    public string Section { get; set; } = string.Empty;

    /// <summary>Display order within the section (ascending).</summary>
    public int SortOrder { get; set; }

    /// <summary>Entry heading (max 160 chars).</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Label / period / category / credential body (max 180 chars).</summary>
    public string? Subtitle { get; set; }

    /// <summary>Body text (max 3000 chars; markdown allowed for project bodies).</summary>
    public string? Description { get; set; }

    /// <summary>Comma-separated tags rendered as chips (max 500 chars).</summary>
    public string? Tags { get; set; }

    /// <summary>HTTPS-only external link.</summary>
    public string? Url { get; set; }

    /// <summary>
    /// Stable URL slug for detail pages (projects: /u/{username}/projects/{slug}).
    /// Generated from the title on create, unique per member, never changed by renames.
    /// </summary>
    public string? Slug { get; set; }

    /// <summary>
    /// Section-specific structured payload as jsonb. Examples:
    ///   projects:    { slug, bodyMarkdown, repoUrl, liveUrl, role, period, showPreview, socialTags[], attachments[] }
    ///   resume:      { fileAssetId, fileName, fileUrl, parsedAt }
    ///   certifications/awards: { credentialUrl, issuer, issuedAt, fileAssetId }
    ///   now:         { updatedAt }
    /// </summary>
    public string? Extra { get; set; }

    /// <summary>When the entry was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When the entry was last updated. Null until first update.</summary>
    public DateTime? UpdatedAt { get; set; }
}
