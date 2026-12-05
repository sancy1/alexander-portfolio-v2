using Microsoft.EntityFrameworkCore;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Domain.Entities;
using SearchService.Infrastructure.Persistence;

namespace SearchService.Infrastructure.Repositories;

public class RecentlyViewedRepository : IRecentlyViewedRepository
{
    private readonly SearchDbContext _context;

    public RecentlyViewedRepository(SearchDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(RecentlyViewed recentlyViewed, CancellationToken cancellationToken = default)
    {
        recentlyViewed.Id = Guid.NewGuid();
        recentlyViewed.ViewedAt = DateTime.UtcNow;
        
        _context.RecentlyViewed.Add(recentlyViewed);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IEnumerable<RecentlyViewed>> GetByUserIdAsync(Guid userId, int limit = 10, CancellationToken cancellationToken = default)
    {
        return await _context.RecentlyViewed
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.ViewedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<RecentlyViewed>> GetBySessionIdAsync(string sessionId, int limit = 10, CancellationToken cancellationToken = default)
    {
        return await _context.RecentlyViewed
            .Where(r => r.SessionId == sessionId)
            .OrderByDescending(r => r.ViewedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task DeleteByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var recentlyViewed = await _context.RecentlyViewed
            .Where(r => r.UserId == userId)
            .ToListAsync(cancellationToken);

        _context.RecentlyViewed.RemoveRange(recentlyViewed);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteBySessionIdAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        var recentlyViewed = await _context.RecentlyViewed
            .Where(r => r.SessionId == sessionId)
            .ToListAsync(cancellationToken);

        _context.RecentlyViewed.RemoveRange(recentlyViewed);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
