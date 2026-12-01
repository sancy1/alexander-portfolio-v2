// File: ProjectService.Domain/Entities/ProjectCategory.cs
// layer:    Domain / Entities
// purpose:  Admin-managed project category — feeds the listing sidebar nav,
//           category filter counts, and per-project categorization.

namespace ProjectService.Domain.Entities;

/// <summary>A project category (e.g. "AI / ML", "Web Application").</summary>
public sealed class ProjectCategory
{
    public Guid Id { get; set; }

    /// <summary>Display name — unique (case-insensitive).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Icon key mapped to a Lucide icon by the frontend.</summary>
    public string IconKey { get; set; } = string.Empty;

    /// <summary>Ordering in the sidebar nav (ascending).</summary>
    public int SortOrder { get; set; }

    /// <summary>Hidden categories are excluded from public facets but kept for history.</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
