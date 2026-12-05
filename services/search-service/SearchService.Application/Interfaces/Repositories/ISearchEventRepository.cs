using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Repositories;

public interface ISearchEventRepository
{
    Task AddAsync(SearchEvent searchEvent, CancellationToken cancellationToken = default);
    Task<IEnumerable<PopularSearch>> GetPopularSearchesAsync(int limit, CancellationToken cancellationToken = default);
    Task<IEnumerable<RecentSearch>> GetRecentSearchesAsync(Guid userId, int limit, CancellationToken cancellationToken = default);
    Task<IEnumerable<SearchEvent>> GetZeroResultSearchesAsync(int limit, CancellationToken cancellationToken = default);
}
