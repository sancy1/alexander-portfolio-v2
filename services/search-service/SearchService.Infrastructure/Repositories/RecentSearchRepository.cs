using Microsoft.EntityFrameworkCore;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Domain.Entities;
using SearchService.Infrastructure.Persistence;

namespace SearchService.Infrastructure.Repositories;

public class RecentSearchRepository : IRecentSearchRepository
{
    private readonly SearchDbContext _context;

    public RecentSearchRepository(SearchDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(RecentSearch recentSearch, CancellationToken cancellationToken = default)
    {
        recentSearch.Id = Guid.NewGuid();
        recentSearch.LastSearchedAt = DateTime.UtcNow;
        
        _context.RecentSearches.Add(recentSearch);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IEnumerable<RecentSearch>> GetByUserIdAsync(Guid userId, int limit = 10, CancellationToken cancellationToken = default)
    {
        return await _context.RecentSearches
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.LastSearchedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task DeleteByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var recentSearches = await _context.RecentSearches
            .Where(r => r.UserId == userId)
            .ToListAsync(cancellationToken);

        _context.RecentSearches.RemoveRange(recentSearches);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<RecentSearch?> GetByUserAndQueryAsync(Guid userId, string query, CancellationToken cancellationToken = default)
    {
        return await _context.RecentSearches
            .FirstOrDefaultAsync(r => r.UserId == userId && r.NormalizedQuery == query, cancellationToken);
    }

    public async Task UpdateAsync(RecentSearch recentSearch, CancellationToken cancellationToken = default)
    {
        recentSearch.LastSearchedAt = DateTime.UtcNow;
        _context.RecentSearches.Update(recentSearch);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
