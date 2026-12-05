using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Repositories;

public interface IRecentSearchRepository
{
    Task AddAsync(RecentSearch recentSearch, CancellationToken cancellationToken = default);
    Task<IEnumerable<RecentSearch>> GetByUserIdAsync(Guid userId, int limit = 10, CancellationToken cancellationToken = default);
    Task DeleteByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<RecentSearch?> GetByUserAndQueryAsync(Guid userId, string query, CancellationToken cancellationToken = default);
    Task UpdateAsync(RecentSearch recentSearch, CancellationToken cancellationToken = default);
}
