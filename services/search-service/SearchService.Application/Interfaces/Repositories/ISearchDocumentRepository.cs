using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Repositories;

public interface ISearchDocumentRepository
{
    Task<SearchDocument?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SearchDocument?> GetByEntityAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchDocument>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchDocument>> SearchAsync(string query, string? category, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchDocument>> SearchWithFuzzyAsync(string query, string? category, int page, int pageSize, double similarityThreshold = 0.3, CancellationToken cancellationToken = default);
    Task<int> CountAsync(string query, string? category, CancellationToken cancellationToken = default);
    Task<int> CountWithFuzzyAsync(string query, string? category, double similarityThreshold = 0.3, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetFacetsAsync(string? query, CancellationToken cancellationToken = default);
    Task AddAsync(SearchDocument document, CancellationToken cancellationToken = default);
    Task UpdateAsync(SearchDocument document, CancellationToken cancellationToken = default);
    Task DeleteAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchDocument>> GetAllAsync(CancellationToken cancellationToken = default);
}
