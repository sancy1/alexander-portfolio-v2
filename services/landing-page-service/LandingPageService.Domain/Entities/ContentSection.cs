// filepath: LandingPageService.Domain/Entities/ContentSection.cs
// layer:    Domain / Entities
// purpose:  Represents a content section of the landing page (intro, identity, story, etc.)

namespace LandingPageService.Domain.Entities;

/// <summary>
/// A content section of the landing page. Each section type (intro, identity, story, etc.)
/// has its own row with JSON content specific to that section type.
/// </summary>
public sealed class ContentSection
{
    /// <summary>Primary key.</summary>
    public Guid Id { get; set; }

    /// <summary>Section type identifier (intro, identity, story, values, interest, passion, hobbies, beyond-code, quote).</summary>
    public string SectionType { get; set; } = string.Empty;

    /// <summary>JSON content specific to this section type.</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>Whether this section is published/visible.</summary>
    public bool IsPublished { get; set; } = true;

    /// <summary>Display order for sections of the same type.</summary>
    public int DisplayOrder { get; set; } = 0;

    /// <summary>Version for optimistic concurrency.</summary>
    public int Version { get; set; } = 1;

    /// <summary>When the section was created.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>When the section was last updated.</summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>User ID who last updated this section.</summary>
    public Guid? UpdatedBy { get; set; }
}
