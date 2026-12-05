using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Repositories;

public interface ISearchSynonymRepository
{
    Task<IEnumerable<SearchSynonym>> GetActiveAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchSynonym>> GetByTermAsync(string term, CancellationToken cancellationToken = default);
    Task AddAsync(SearchSynonym synonym, CancellationToken cancellationToken = default);
    Task UpdateAsync(SearchSynonym synonym, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
