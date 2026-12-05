using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Repositories;

public interface ISearchClickEventRepository
{
    Task AddAsync(SearchClickEvent clickEvent, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchClickEvent>> GetBySearchEventIdAsync(Guid searchEventId, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchClickEvent>> GetByDocumentIdAsync(Guid documentId, CancellationToken cancellationToken = default);
    Task<int> GetClickCountAsync(Guid documentId, CancellationToken cancellationToken = default);
}
