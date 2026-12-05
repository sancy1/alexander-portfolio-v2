using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Repositories;

public interface IRecentlyViewedRepository
{
    Task AddAsync(RecentlyViewed recentlyViewed, CancellationToken cancellationToken = default);
    Task<IEnumerable<RecentlyViewed>> GetByUserIdAsync(Guid userId, int limit = 10, CancellationToken cancellationToken = default);
    Task<IEnumerable<RecentlyViewed>> GetBySessionIdAsync(string sessionId, int limit = 10, CancellationToken cancellationToken = default);
    Task DeleteByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task DeleteBySessionIdAsync(string sessionId, CancellationToken cancellationToken = default);
}
