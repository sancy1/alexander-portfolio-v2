// File: ProjectService.Infrastructure/Services/ProjectQueryService.cs
// layer:    Infrastructure / Services
// purpose:  Public read-side for the project showcase — faceted listing,
//           detail with prev/next, category facets. Serves only published rows.

using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProjectService.Application.Interfaces;
using ProjectService.Domain.Entities;
using ProjectService.Infrastructure.Persistence;

namespace ProjectService.Infrastructure.Services;

public sealed class ProjectQueryService : IProjectQueryService
{
    private readonly AppDbContext _db;

    public ProjectQueryService(AppDbContext db) => _db = db;

    public async Task<ProjectListResult> ListAsync(ProjectQuery query, CancellationToken ct = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 50);

        var baseQuery = _db.Projects.AsNoTracking()
            .Where(p => p.Status == ProjectStatus.Published);

        // Facets are computed on the filtered set EXCLUDING the dimension being counted
        // (standard faceted-search semantics): tab counts ignore the tab filter, etc.
        var facets = await ComputeFacetsAsync(baseQuery, query, ct);

        var filtered = ApplyFilters(baseQuery, query);
        var total = await filtered.CountAsync(ct);

        var ordered = ApplySort(filtered, query.Sort);
        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var categoryNames = await _db.ProjectCategories.AsNoTracking()
            .Where(c => items.Select(i => i.CategoryId).Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct);

        var dtos = items.Select(p => ToCard(p, categoryNames)).ToList();

        return new ProjectListResult(
            dtos, total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize),
            facets);
    }

    public async Task<ProjectDetailDto?> GetBySlugAsync(string slug, CancellationToken ct = default)
    {
        var project = await _db.Projects.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == slug && p.Status == ProjectStatus.Published, ct);
        if (project is null) return null;

        var categoryName = await _db.ProjectCategories.AsNoTracking()
            .Where(c => c.Id == project.CategoryId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(ct) ?? string.Empty;

        // Prev/next by canonical ordering: sort_order asc, then published_at desc.
        // Use two targeted queries instead of loading all projects.
        var prevProject = await _db.Projects.AsNoTracking()
            .Where(p => p.Status == ProjectStatus.Published)
            .Where(p => p.SortOrder < project.SortOrder ||
                       (p.SortOrder == project.SortOrder && p.PublishedAt > project.PublishedAt))
            .OrderByDescending(p => p.SortOrder)
            .ThenBy(p => p.PublishedAt)
            .Select(p => new { p.Slug, p.Name })
            .FirstOrDefaultAsync(ct);

        var nextProject = await _db.Projects.AsNoTracking()
            .Where(p => p.Status == ProjectStatus.Published)
            .Where(p => p.SortOrder > project.SortOrder ||
                       (p.SortOrder == project.SortOrder && p.PublishedAt < project.PublishedAt))
            .OrderBy(p => p.SortOrder)
            .ThenByDescending(p => p.PublishedAt)
            .Select(p => new { p.Slug, p.Name })
            .FirstOrDefaultAsync(ct);

        ProjectNeighbor? prev = prevProject is not null ? new ProjectNeighbor(prevProject.Slug, prevProject.Name) : null;
        ProjectNeighbor? next = nextProject is not null ? new ProjectNeighbor(nextProject.Slug, nextProject.Name) : null;

        // Related: same category, published, exclude self, limit 4
        var relatedProjects = await _db.Projects.AsNoTracking()
            .Where(p => p.Status == ProjectStatus.Published && p.CategoryId == project.CategoryId && p.Id != project.Id)
            .OrderByDescending(p => p.PublishedAt)
            .Take(4)
            .ToListAsync(ct);

        var relatedCatNames = await _db.ProjectCategories.AsNoTracking()
            .Where(c => relatedProjects.Select(r => r.CategoryId).Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct);

        var relatedDtos = relatedProjects.Select(r => ToCard(r, relatedCatNames)).ToList();

        var card = ToCard(project, new Dictionary<Guid, string> { [project.CategoryId] = categoryName });

        return new ProjectDetailDto(card, project.Content, project.Seo, project.Links, project.Demo, prev, next, relatedDtos);
    }

    public async Task<ProjectDetailDto?> GetByPreviewTokenAsync(string token, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var previewToken = await _db.PreviewTokens.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Token == token && t.ExpiresAt > now && t.UseCount < t.MaxUses, ct);
        if (previewToken is null) return null;

        // Atomic use-count increment to prevent race conditions.
        // Uses a single UPDATE with WHERE clause to ensure only one request can increment.
        var rowsAffected = await _db.Database.ExecuteSqlRawAsync(
            @"UPDATE project.preview_tokens
              SET use_count = use_count + 1,
                  used_at = CASE WHEN use_count + 1 >= max_uses THEN @now ELSE used_at END
              WHERE id = @id AND use_count < max_uses AND expires_at > @now",
            new Npgsql.NpgsqlParameter("@id", previewToken.Id),
            new Npgsql.NpgsqlParameter("@now", now),
            ct);

        if (rowsAffected == 0)
        {
            // Token was consumed by a concurrent request
            return null;
        }

        // Fetch project regardless of status (draft preview)
        var project = await _db.Projects.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == previewToken.ProjectId, ct);
        if (project is null) return null;

        var categoryName = await _db.ProjectCategories.AsNoTracking()
            .Where(c => c.Id == project.CategoryId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(ct) ?? string.Empty;

        var card = ToCard(project, new Dictionary<Guid, string> { [project.CategoryId] = categoryName });

        // No prev/next or related for draft previews
        return new ProjectDetailDto(card, project.Content, project.Seo, project.Links, project.Demo, null, null, Array.Empty<ProjectCardDto>());
    }

    public async Task<IReadOnlyList<CategoryFacet>> GetCategoriesAsync(CancellationToken ct = default)
    {
        var categories = await _db.ProjectCategories.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.SortOrder)
            .ToListAsync(ct);

        var counts = await _db.Projects.AsNoTracking()
            .Where(p => p.Status == ProjectStatus.Published)
            .GroupBy(p => p.CategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Count, ct);

        return categories.Select(c => new CategoryFacet(
            c.Id, c.Name, c.IconKey,
            counts.TryGetValue(c.Id, out var n) ? n : 0)).ToList();
    }

    // ---- internals ---------------------------------------------------------

    private static IQueryable<Project> ApplyFilters(IQueryable<Project> q, ProjectQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Tab) && !string.Equals(query.Tab, "all", StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<ProjectTab>(query.Tab, ignoreCase: true, out var tab))
                q = q.Where(p => p.Tab == tab);
        }
        if (query.CategoryId is { } catId)
            q = q.Where(p => p.CategoryId == catId);
        if (query.Year is { } year)
            q = q.Where(p => p.Year == year);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            // Escape LIKE wildcards to prevent pattern injection
            var escapedTerm = term
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_");
            q = q.Where(p =>
                EF.Functions.ILike(p.Name, $"%{escapedTerm}%") ||
                EF.Functions.ILike(p.Description, $"%{escapedTerm}%") ||
                (p.Tags != null && EF.Functions.ILike(p.Tags, $"%{escapedTerm}%")));
        }
        return q;
    }

    private static IQueryable<Project> ApplySort(IQueryable<Project> q, string? sort) => sort?.ToLowerInvariant() switch
    {
        "oldest" => q.OrderBy(p => p.PublishedAt ?? DateTime.MaxValue).ThenBy(p => p.SortOrder),
        "az" => q.OrderBy(p => p.Name),
        "za" => q.OrderByDescending(p => p.Name),
        _ => q.OrderByDescending(p => p.PublishedAt ?? DateTime.MinValue).ThenBy(p => p.SortOrder),
    };

    private async Task<ProjectFacets> ComputeFacetsAsync(IQueryable<Project> baseQuery, ProjectQuery query, CancellationToken ct)
    {
        // Tab counts: ignore tab filter, respect other filters.
        var tabQuery = ApplyFilters(baseQuery, query with { Tab = null });
        var tabCounts = await tabQuery
            .GroupBy(p => p.Tab)
            .Select(g => new { Tab = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var totalForTabs = await tabQuery.CountAsync(ct);
        var tabs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["all"] = totalForTabs,
        };
        foreach (var t in tabCounts)
            tabs[t.Tab.ToString().ToLowerInvariant()] = t.Count;

        // Category counts: ignore category filter, respect other filters.
        var catQuery = ApplyFilters(baseQuery, query with { CategoryId = null });
        var catCounts = await catQuery
            .GroupBy(p => p.CategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Count, ct);
        var categories = await _db.ProjectCategories.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.SortOrder)
            .ToListAsync(ct);
        var catFacets = categories.Select(c => new CategoryFacet(
            c.Id, c.Name, c.IconKey,
            catCounts.TryGetValue(c.Id, out var n) ? n : 0)).ToList();

        // Year facets: distinct years from published projects.
        var years = await baseQuery
            .Select(p => p.Year)
            .Distinct()
            .OrderByDescending(y => y)
            .ToListAsync(ct);

        return new ProjectFacets(tabs, catFacets, years);
    }

    private static ProjectCardDto ToCard(Project p, IReadOnlyDictionary<Guid, string> categoryNames)
    {
        var tags = string.IsNullOrWhiteSpace(p.Tags)
            ? Array.Empty<string>()
            : p.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return new ProjectCardDto(
            p.Id, p.Slug, p.Name, p.Description, tags,
            p.CategoryId,
            categoryNames.TryGetValue(p.CategoryId, out var cn) ? cn : string.Empty,
            p.Tab.ToString().ToLowerInvariant(),
            p.Year, p.IsFeatured, p.IconKey, p.HueFrom, p.HueTo,
            p.PublishedAt, p.Demo);
    }
}
