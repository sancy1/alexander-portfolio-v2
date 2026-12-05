using Microsoft.EntityFrameworkCore;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Application.Interfaces.Services;
using SearchService.Domain.Entities;
using SearchService.Infrastructure.Persistence;

namespace SearchService.Infrastructure.Repositories;

public class SearchEventRepository : ISearchEventRepository
{
    private readonly SearchDbContext _context;

    public SearchEventRepository(SearchDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(SearchEvent searchEvent, CancellationToken cancellationToken = default)
    {
        searchEvent.Id = Guid.NewGuid();
        searchEvent.CreatedAt = DateTime.UtcNow;
        
        _context.SearchEvents.Add(searchEvent);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IEnumerable<PopularSearch>> GetPopularSearchesAsync(int limit, CancellationToken cancellationToken = default)
    {
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
        
        var popularSearches = await _context.SearchEvents
            .Where(e => e.CreatedAt >= thirtyDaysAgo && e.ResultCount > 0)
            .GroupBy(e => e.NormalizedQuery)
            .Select(g => new PopularSearch
            {
                Query = g.Key,
                Count = g.Count()
            })
            .OrderByDescending(p => p.Count)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return popularSearches;
    }

    public async Task<IEnumerable<RecentSearch>> GetRecentSearchesAsync(Guid userId, int limit, CancellationToken cancellationToken = default)
    {
        var recentSearches = await _context.RecentSearches
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.LastSearchedAt)
            .Take(limit)
            .Select(r => new RecentSearch
            {
                NormalizedQuery = r.NormalizedQuery,
                LastSearchedAt = r.LastSearchedAt
            })
            .ToListAsync(cancellationToken);

        return recentSearches;
    }

    public async Task<IEnumerable<SearchEvent>> GetZeroResultSearchesAsync(int limit, CancellationToken cancellationToken = default)
    {
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
        
        var zeroResultSearches = await _context.SearchEvents
            .Where(e => e.CreatedAt >= thirtyDaysAgo && e.ResultCount == 0)
            .GroupBy(e => e.NormalizedQuery)
            .Select(g => new SearchEvent
            {
                NormalizedQuery = g.Key,
                ResultCount = 0,
                CreatedAt = g.Max(e => e.CreatedAt)
            })
            .OrderByDescending(e => e.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return zeroResultSearches;
    }
}
