// File: ProjectService.API/DTOs/ProjectUpsertRequestDto.cs
// Purpose: Admin create/update payload for a project.

using ProjectService.Application.Interfaces;
using ProjectService.Domain.Entities;

namespace ProjectService.API.DTOs;

public sealed class ProjectUpsertRequestDto
{
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Tags { get; set; }
    public Guid CategoryId { get; set; }
    public string Tab { get; set; } = "personal";   // featured | personal | experimental
    public int Year { get; set; }
    public bool IsFeatured { get; set; }
    public string IconKey { get; set; } = string.Empty;
    public string HueFrom { get; set; } = string.Empty;
    public string HueTo { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public string? Content { get; set; }   // jsonb detail payload
    public string? Seo { get; set; }
    public string? Links { get; set; }
    public string? Demo { get; set; }      // typed demo config jsonb
    public int? ExpectedVersion { get; set; }

    public ProjectUpsertRequest ToRequest() => new(
        Slug, Name, Description, Tags, CategoryId,
        Enum.TryParse<ProjectTab>(Tab, ignoreCase: true, out var t) ? t : ProjectTab.Personal,
        Year, IsFeatured, IconKey, HueFrom, HueTo, SortOrder,
        Content, Seo, Links, Demo, ExpectedVersion);
}

/// <summary>Partial update payload — null fields are left unchanged.</summary>
public sealed class ProjectPatchRequestDto
{
    public string? Slug { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? Tags { get; set; }
    public Guid? CategoryId { get; set; }
    public string? Tab { get; set; }
    public int? Year { get; set; }
    public bool? IsFeatured { get; set; }
    public string? IconKey { get; set; }
    public string? HueFrom { get; set; }
    public string? HueTo { get; set; }
    public int? SortOrder { get; set; }
    public string? Content { get; set; }
    public string? Seo { get; set; }
    public string? Links { get; set; }
    public string? Demo { get; set; }
    public int? ExpectedVersion { get; set; }

    public ProjectPatchRequest ToRequest() => new(
        Slug, Name, Description, Tags, CategoryId,
        Tab is not null && Enum.TryParse<ProjectTab>(Tab, ignoreCase: true, out var t) ? t : null,
        Year, IsFeatured, IconKey, HueFrom, HueTo, SortOrder,
        Content, Seo, Links, Demo, ExpectedVersion);
}
