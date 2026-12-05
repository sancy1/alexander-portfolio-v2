using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Repositories;

public interface IContentTypeRepository
{
    Task<IEnumerable<SearchContentType>> GetAllAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<SearchContentType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SearchContentType?> GetByServiceAndEntityAsync(string serviceName, string entityType, CancellationToken cancellationToken = default);
    Task AddAsync(SearchContentType contentType, CancellationToken cancellationToken = default);
    Task UpdateAsync(SearchContentType contentType, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
