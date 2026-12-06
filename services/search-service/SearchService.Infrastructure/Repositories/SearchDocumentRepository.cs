using Microsoft.EntityFrameworkCore;
using Npgsql;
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

    // Builds a safe tsquery string: OR-joined, double-quoted terms.
    // Prevents to_tsquery syntax errors on multi-word or special-character input.
    private static string ToOrTsQuery(string query)
    {
        var terms = query
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Replace("\"", string.Empty))
            .Where(t => t.Length > 0);

        return string.Join(" | ", terms.Select(t => $"\"{t}\""));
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
            var tsQuery = EF.Functions.ToTsQuery("english", ToOrTsQuery(query));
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
            var hasCategory = !string.IsNullOrWhiteSpace(category) && category != "all";
            var tsQueryString = ToOrTsQuery(query);
            var categoryParam = hasCategory ? category : null;

            // Combine full-text search with fuzzy matching using parameterized query
            var fuzzyResults = await _context.SearchDocuments
                .FromSqlRaw(@"
                    SELECT * FROM ""SearchDocuments""
                    WHERE ""Visibility"" = 'public'
                    AND (
                        ""SearchVector"" @@ to_tsquery('english', @tsQuery)
                        OR similarity(""Title"", @query) > @threshold
                        OR similarity(""Description"", @query) > @threshold
                    )
                    AND (@category::text IS NULL OR ""Category"" = @category)
                    ORDER BY
                        ts_rank(""SearchVector"", to_tsquery('english', @tsQuery)) DESC,
                        similarity(""Title"", @query) DESC,
                        ""PopularityScore"" DESC,
                        ""PublishedAt"" DESC
                    LIMIT @limit OFFSET @offset",
                    new NpgsqlParameter("tsQuery", tsQueryString),
                    new NpgsqlParameter("query", query),
                    new NpgsqlParameter("threshold", similarityThreshold),
                    new NpgsqlParameter("category", (object?)categoryParam ?? DBNull.Value),
                    new NpgsqlParameter("limit", pageSize),
                    new NpgsqlParameter("offset", (page - 1) * pageSize))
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
            var tsQuery = EF.Functions.ToTsQuery("english", ToOrTsQuery(query));
            queryable = queryable.Where(d => d.SearchVector != null && d.SearchVector.Matches(tsQuery));
        }

        return await queryable.CountAsync(cancellationToken);
    }

    public async Task<int> CountWithFuzzyAsync(string query, string? category, double similarityThreshold = 0.3, CancellationToken cancellationToken = default)
    {
        var hasCategory = !string.IsNullOrWhiteSpace(category) && category != "all";

        if (string.IsNullOrWhiteSpace(query))
        {
            var queryable = _context.SearchDocuments.Where(d => d.Visibility == "public");
            if (hasCategory)
            {
                queryable = queryable.Where(d => d.Category == category);
            }
            return await queryable.CountAsync(cancellationToken);
        }

        var tsQueryString = ToOrTsQuery(query);
        var categoryParam = hasCategory ? category : null;

        // Use parameterized raw SQL to prevent SQL injection
        var sql = @"
            SELECT * FROM ""SearchDocuments""
            WHERE ""Visibility"" = 'public'
            AND (
                ""SearchVector"" @@ to_tsquery('english', @tsQuery)
                OR similarity(""Title"", @query) > @threshold
                OR similarity(""Description"", @query) > @threshold
            )
            AND (@category::text IS NULL OR ""Category"" = @category)";

        var parameters = new[]
        {
            new Npgsql.NpgsqlParameter("tsQuery", tsQueryString),
            new Npgsql.NpgsqlParameter("query", query),
            new Npgsql.NpgsqlParameter("threshold", similarityThreshold),
            new Npgsql.NpgsqlParameter("category", (object?)categoryParam ?? DBNull.Value)
        };

        // Use FromSqlRaw with CountAsync for efficiency
        return await _context.SearchDocuments
            .FromSqlRaw(sql, parameters)
            .CountAsync(cancellationToken);
    }

    public async Task<Dictionary<string, int>> GetFacetsAsync(string? query, CancellationToken cancellationToken = default)
    {
        var queryable = _context.SearchDocuments
            .Where(d => d.Visibility == "public");

        if (!string.IsNullOrWhiteSpace(query))
        {
            var tsQuery = EF.Functions.ToTsQuery("english", ToOrTsQuery(query));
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

        _context.SearchDocuments.Add(document);
        await _context.SaveChangesAsync(cancellationToken);

        await RefreshSearchVectorAsync(document, cancellationToken);
    }

    public async Task UpdateAsync(SearchDocument document, CancellationToken cancellationToken = default)
    {
        document.UpdatedAt = DateTime.UtcNow;
        document.IndexedAt = DateTime.UtcNow;

        _context.SearchDocuments.Update(document);
        await _context.SaveChangesAsync(cancellationToken);

        await RefreshSearchVectorAsync(document, cancellationToken);
    }

    // Weighted search vector per plan: title=A, keywords+tags=B, description=C, content=D
    private async Task RefreshSearchVectorAsync(SearchDocument document, CancellationToken cancellationToken)
    {
        var keywordsAndTags = string.Join(' ', (document.Keywords ?? Array.Empty<string>())
            .Concat(document.Tags ?? Array.Empty<string>()));

        await _context.Database.ExecuteSqlRawAsync(@"
            UPDATE ""SearchDocuments"" SET ""SearchVector"" =
                setweight(to_tsvector('english', {0}), 'A') ||
                setweight(to_tsvector('english', coalesce({1}, '')), 'B') ||
                setweight(to_tsvector('english', coalesce({2}, '')), 'C') ||
                setweight(to_tsvector('english', coalesce({3}, '')), 'D')
            WHERE ""Id"" = {4}",
            document.Title,
            keywordsAndTags,
            document.Description ?? string.Empty,
            document.ContentText ?? string.Empty,
            document.Id,
            cancellationToken);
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
