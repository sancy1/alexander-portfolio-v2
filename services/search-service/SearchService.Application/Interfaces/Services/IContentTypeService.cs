using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Services;

public interface IContentTypeService
{
    Task<IEnumerable<SearchContentType>> GetAllAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<SearchContentType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SearchContentType> RegisterAsync(SearchContentType contentType, CancellationToken cancellationToken = default);
    Task UpdateAsync(SearchContentType contentType, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(string serviceName, string entityType, CancellationToken cancellationToken = default);
}
