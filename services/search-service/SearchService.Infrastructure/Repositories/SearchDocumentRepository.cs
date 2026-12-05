using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Domain.Entities;
using SearchService.Infrastructure.Persistence;

namespace SearchService.Infrastructure.Repositories;

public class SearchDocumentRepository : ISearchDocumentRepository
{
    private readonly SearchDbContext _context;

    public SearchDocumentRepository(SearchDbContext context)
    {
        _context = context;
    }

    public async Task<SearchDocument?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.SearchDocuments
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
    }

    public async Task<SearchDocument?> GetByEntityAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default)
    {
        return await _context.SearchDocuments
            .FirstOrDefaultAsync(d => d.EntityType == entityType && d.EntityId == entityId, cancellationToken);
    }

    public async Task<IEnumerable<SearchDocument>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        return await _context.SearchDocuments
            .Where(d => idList.Contains(d.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<SearchDocument>> SearchAsync(string query, string? category, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var queryable = _context.SearchDocuments
            .Where(d => d.Visibility == "public");

        if (!string.IsNullOrWhiteSpace(category) && category != "all")
        {
            queryable = queryable.Where(d => d.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            // Use PostgreSQL full-text search with SearchVector column
            var tsQuery = EF.Functions.ToTsQuery("english", query);
            queryable = queryable.Where(d => d.SearchVector != null && d.SearchVector.Matches(tsQuery));
        }

        return await queryable
            .OrderByDescending(d => d.PopularityScore)
            .ThenByDescending(d => d.PublishedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<SearchDocument>> SearchWithFuzzyAsync(string query, string? category, int page, int pageSize, double similarityThreshold = 0.3, CancellationToken cancellationToken = default)
    {
        var queryable = _context.SearchDocuments
            .Where(d => d.Visibility == "public");

        if (!string.IsNullOrWhiteSpace(category) && category != "all")
        {
            queryable = queryable.Where(d => d.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            // Combine full-text search with fuzzy matching
            var tsQuery = EF.Functions.ToTsQuery("english", query);
            
            // Use raw SQL for fuzzy matching with pg_trgm
            var fuzzyResults = await _context.SearchDocuments
                .FromSqlRaw(@"
                    SELECT * FROM ""SearchDocuments""
                    WHERE ""Visibility"" = 'public'
                    AND (
                        ""SearchVector"" @@ to_tsquery('english', {0})
                        OR similarity(""Title"", {0}) > {1}
                        OR similarity(""Description"", {0}) > {1}
                    )
                    {2}
                    ORDER BY 
                        ts_rank(""SearchVector"", to_tsquery('english', {0})) DESC,
                        similarity(""Title"", {0}) DESC,
                        ""PopularityScore"" DESC,
                        ""PublishedAt"" DESC
                    LIMIT {3} OFFSET {4}",
                    query, similarityThreshold,
                    !string.IsNullOrWhiteSpace(category) && category != "all" ? $"AND \"Category\" = '{category}'" : "",
                    pageSize, (page - 1) * pageSize)
                .ToListAsync(cancellationToken);

            return fuzzyResults;
        }

        return await queryable
            .OrderByDescending(d => d.PopularityScore)
            .ThenByDescending(d => d.PublishedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CountAsync(string query, string? category, CancellationToken cancellationToken = default)
    {
        var queryable = _context.SearchDocuments
            .Where(d => d.Visibility == "public");

        if (!string.IsNullOrWhiteSpace(category) && category != "all")
        {
            queryable = queryable.Where(d => d.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var tsQuery = EF.Functions.ToTsQuery("english", query);
            queryable = queryable.Where(d => d.SearchVector != null && d.SearchVector.Matches(tsQuery));
        }

        return await queryable.CountAsync(cancellationToken);
    }

    public async Task<Dictionary<string, int>> GetFacetsAsync(string? query, CancellationToken cancellationToken = default)
    {
        var queryable = _context.SearchDocuments
            .Where(d => d.Visibility == "public");

        if (!string.IsNullOrWhiteSpace(query))
        {
            var tsQuery = EF.Functions.ToTsQuery("english", query);
            queryable = queryable.Where(d => d.SearchVector != null && d.SearchVector.Matches(tsQuery));
        }

        var facets = await queryable
            .GroupBy(d => d.Category)
            .Select(g => new { Category = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return facets.ToDictionary(f => f.Category, f => f.Count);
    }

    public async Task AddAsync(SearchDocument document, CancellationToken cancellationToken = default)
    {
        document.Id = Guid.NewGuid();
        document.IndexedAt = DateTime.UtcNow;
        document.CreatedAt = DateTime.UtcNow;
        document.UpdatedAt = DateTime.UtcNow;
        
        // Generate search vector from title, description, and content
        if (!string.IsNullOrWhiteSpace(document.Title) || !string.IsNullOrWhiteSpace(document.Description) || !string.IsNullOrWhiteSpace(document.ContentText))
        {
            var searchText = $"{document.Title} {document.Description ?? ""} {document.ContentText ?? ""}";
            document.SearchVector = EF.Functions.ToTsVector("english", searchText);
        }
        
        _context.SearchDocuments.Add(document);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(SearchDocument document, CancellationToken cancellationToken = default)
    {
        document.UpdatedAt = DateTime.UtcNow;
        document.IndexedAt = DateTime.UtcNow;
        
        // Regenerate search vector
        if (!string.IsNullOrWhiteSpace(document.Title) || !string.IsNullOrWhiteSpace(document.Description) || !string.IsNullOrWhiteSpace(document.ContentText))
        {
            var searchText = $"{document.Title} {document.Description ?? ""} {document.ContentText ?? ""}";
            document.SearchVector = EF.Functions.ToTsVector("english", searchText);
        }
        
        _context.SearchDocuments.Update(document);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default)
    {
        var document = await GetByEntityAsync(entityType, entityId, cancellationToken);
        if (document != null)
        {
            _context.SearchDocuments.Remove(document);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IEnumerable<SearchDocument>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SearchDocuments
            .Where(d => d.Visibility == "public")
            .ToListAsync(cancellationToken);
    }
}
