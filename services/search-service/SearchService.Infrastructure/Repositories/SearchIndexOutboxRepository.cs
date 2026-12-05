using Microsoft.EntityFrameworkCore;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Domain.Entities;
using SearchService.Infrastructure.Persistence;

namespace SearchService.Infrastructure.Repositories;

public class SearchIndexOutboxRepository : ISearchIndexOutboxRepository
{
    private readonly SearchDbContext _context;

    public SearchIndexOutboxRepository(SearchDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(SearchIndexOutbox outbox, CancellationToken cancellationToken = default)
    {
        outbox.Id = Guid.NewGuid();
        outbox.CreatedAt = DateTime.UtcNow;
        outbox.UpdatedAt = DateTime.UtcNow;
        
        _context.SearchIndexOutbox.Add(outbox);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IEnumerable<SearchIndexOutbox>> GetPendingAsync(int limit, CancellationToken cancellationToken = default)
    {
        return await _context.SearchIndexOutbox
            .Where(o => o.Status == "pending" || o.Status == "failed")
            .OrderBy(o => o.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<SearchIndexOutbox>> GetAllAsync(int limit, CancellationToken cancellationToken = default)
    {
        return await _context.SearchIndexOutbox
            .Where(o => o.Status != "permanently_failed")
            .OrderBy(o => o.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<SearchIndexOutbox>> GetByEntityAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default)
    {
        return await _context.SearchIndexOutbox
            .Where(o => o.EntityType == entityType && o.EntityId == entityId)
            .OrderBy(o => o.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<SearchIndexOutbox>> GetByEntityTypesAsync(IEnumerable<string> entityTypes, int limit, CancellationToken cancellationToken = default)
    {
        var types = entityTypes.ToList();
        if (types.Count == 0)
        {
            return Enumerable.Empty<SearchIndexOutbox>();
        }

        return await _context.SearchIndexOutbox
            .Where(o => types.Contains(o.EntityType) && o.Status != "permanently_failed")
            .OrderBy(o => o.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<SearchIndexOutbox?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.SearchIndexOutbox
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
    }

    public async Task UpdateAsync(SearchIndexOutbox outbox, CancellationToken cancellationToken = default)
    {
        outbox.UpdatedAt = DateTime.UtcNow;
        
        _context.SearchIndexOutbox.Update(outbox);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> GetPendingCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SearchIndexOutbox
            .CountAsync(o => o.Status == "pending" || o.Status == "failed", cancellationToken);
    }

    public async Task<int> GetFailedCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SearchIndexOutbox
            .CountAsync(o => o.Status == "failed", cancellationToken);
    }
}
