using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Repositories;

public interface ISearchIndexOutboxRepository
{
    Task AddAsync(SearchIndexOutbox outbox, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchIndexOutbox>> GetPendingAsync(int limit, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchIndexOutbox>> GetAllAsync(int limit, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchIndexOutbox>> GetByEntityAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchIndexOutbox>> GetByEntityTypesAsync(IEnumerable<string> entityTypes, int limit, CancellationToken cancellationToken = default);
    Task<SearchIndexOutbox?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task UpdateAsync(SearchIndexOutbox outbox, CancellationToken cancellationToken = default);
    Task<int> GetPendingCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetFailedCountAsync(CancellationToken cancellationToken = default);
}
