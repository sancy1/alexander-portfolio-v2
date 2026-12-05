using Microsoft.EntityFrameworkCore;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Domain.Entities;
using SearchService.Infrastructure.Persistence;

namespace SearchService.Infrastructure.Repositories;

public class ContentTypeRepository : IContentTypeRepository
{
    private readonly SearchDbContext _context;

    public ContentTypeRepository(SearchDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<SearchContentType>> GetAllAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var query = _context.SearchContentTypes.AsQueryable();
        
        if (activeOnly)
        {
            query = query.Where(ct => ct.IsActive);
        }

        return await query
            .OrderBy(ct => ct.ServiceName)
            .ThenBy(ct => ct.EntityType)
            .ToListAsync(cancellationToken);
    }

    public async Task<SearchContentType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.SearchContentTypes
            .FirstOrDefaultAsync(ct => ct.Id == id, cancellationToken);
    }

    public async Task<SearchContentType?> GetByServiceAndEntityAsync(string serviceName, string entityType, CancellationToken cancellationToken = default)
    {
        return await _context.SearchContentTypes
            .FirstOrDefaultAsync(ct => ct.ServiceName == serviceName && ct.EntityType == entityType, cancellationToken);
    }

    public async Task AddAsync(SearchContentType contentType, CancellationToken cancellationToken = default)
    {
        contentType.Id = Guid.NewGuid();
        contentType.RegisteredAt = DateTime.UtcNow;
        contentType.UpdatedAt = DateTime.UtcNow;
        
        _context.SearchContentTypes.Add(contentType);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(SearchContentType contentType, CancellationToken cancellationToken = default)
    {
        contentType.UpdatedAt = DateTime.UtcNow;
        
        _context.SearchContentTypes.Update(contentType);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var contentType = await GetByIdAsync(id, cancellationToken);
        if (contentType != null)
        {
            _context.SearchContentTypes.Remove(contentType);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
