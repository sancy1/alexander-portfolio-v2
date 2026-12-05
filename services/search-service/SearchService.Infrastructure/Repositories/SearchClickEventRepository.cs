using Microsoft.EntityFrameworkCore;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Domain.Entities;
using SearchService.Infrastructure.Persistence;

namespace SearchService.Infrastructure.Repositories;

public class SearchClickEventRepository : ISearchClickEventRepository
{
    private readonly SearchDbContext _context;

    public SearchClickEventRepository(SearchDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(SearchClickEvent clickEvent, CancellationToken cancellationToken = default)
    {
        clickEvent.Id = Guid.NewGuid();
        clickEvent.CreatedAt = DateTime.UtcNow;
        
        _context.SearchClickEvents.Add(clickEvent);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IEnumerable<SearchClickEvent>> GetBySearchEventIdAsync(Guid searchEventId, CancellationToken cancellationToken = default)
    {
        return await _context.SearchClickEvents
            .Where(c => c.SearchEventId == searchEventId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<SearchClickEvent>> GetByDocumentIdAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        return await _context.SearchClickEvents
            .Where(c => c.DocumentId == documentId)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetClickCountAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        return await _context.SearchClickEvents
            .CountAsync(c => c.DocumentId == documentId, cancellationToken);
    }
}
