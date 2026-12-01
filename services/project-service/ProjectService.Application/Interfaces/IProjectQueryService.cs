// File: ProjectService.Application/Interfaces/IProjectQueryService.cs
// Purpose: Public read-side queries for the project showcase (listing, detail, facets).
// Layer: Application

using ProjectService.Domain.Entities;

namespace ProjectService.Application.Interfaces;

/// <summary>Faceted filter + sort + pagination parameters for the public listing.</summary>
public sealed record ProjectQuery(
    string? Tab,        // "all" | "featured" | "personal" | "experimental"
    Guid? CategoryId,   // null = all categories
    int? Year,          // null = all years
    string? Search,     // name/desc/tags substring
    string? Sort,       // "latest" | "oldest" | "az" | "za" (default latest)
    int Page,
    int PageSize);

/// <summary>One row of the public project grid.</summary>
public sealed record ProjectCardDto(
    Guid Id,
    string Slug,
    string Name,
    string Description,
    IReadOnlyList<string> Tags,
    Guid CategoryId,
    string CategoryName,
    string Tab,
    int Year,
    bool IsFeatured,
    string IconKey,
    string HueFrom,
    string HueTo,
    DateTime? PublishedAt,
    string? Demo);   // typed demo config jsonb

/// <summary>Facet counts for the listing sidebar/tabs.</summary>
public sealed record ProjectFacets(
    IReadOnlyDictionary<string, int> Tabs,
    IReadOnlyList<CategoryFacet> Categories,
    IReadOnlyList<int> Years);

/// <summary>Category facet: id, name, icon, count of published projects.</summary>
public sealed record CategoryFacet(Guid Id, string Name, string IconKey, int Count);

/// <summary>Paged listing result.</summary>
public sealed record ProjectListResult(
    IReadOnlyList<ProjectCardDto> Items,
    int Total,
    int Page,
    int PageSize,
    int TotalPages,
    ProjectFacets Facets);

/// <summary>Adjacent project for prev/next navigation.</summary>
public sealed record ProjectNeighbor(string Slug, string Name);

/// <summary>Full project detail for the public detail/demo page.</summary>
public sealed record ProjectDetailDto(
    ProjectCardDto Card,
    string? Content,    // jsonb detail payload (liveDemo, capabilities, etc.)
    string? Seo,
    string? Links,
    string? Demo,       // typed demo config jsonb
    ProjectNeighbor? Prev,
    ProjectNeighbor? Next,
    IReadOnlyList<ProjectCardDto> Related);   // related-by-category (excludes self)

/// <summary>Public read-side service — serves only published projects.</summary>
public interface IProjectQueryService
{
    Task<ProjectListResult> ListAsync(ProjectQuery query, CancellationToken ct = default);
    Task<ProjectDetailDto?> GetBySlugAsync(string slug, CancellationToken ct = default);
    Task<ProjectDetailDto?> GetByPreviewTokenAsync(string token, CancellationToken ct = default);
    Task<IReadOnlyList<CategoryFacet>> GetCategoriesAsync(CancellationToken ct = default);
}
