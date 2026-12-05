using Microsoft.EntityFrameworkCore;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Domain.Entities;
using SearchService.Infrastructure.Persistence;

namespace SearchService.Infrastructure.Repositories;

public class SearchSynonymRepository : ISearchSynonymRepository
{
    private readonly SearchDbContext _context;

    public SearchSynonymRepository(SearchDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<SearchSynonym>> GetActiveAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SearchSynonyms
            .Where(s => s.IsActive)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<SearchSynonym>> GetByTermAsync(string term, CancellationToken cancellationToken = default)
    {
        return await _context.SearchSynonyms
            .Where(s => s.IsActive && (s.Term == term || s.Synonyms.Contains(term)))
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(SearchSynonym synonym, CancellationToken cancellationToken = default)
    {
        synonym.Id = Guid.NewGuid();
        synonym.CreatedAt = DateTime.UtcNow;
        synonym.UpdatedAt = DateTime.UtcNow;

        _context.SearchSynonyms.Add(synonym);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(SearchSynonym synonym, CancellationToken cancellationToken = default)
    {
        synonym.UpdatedAt = DateTime.UtcNow;
        _context.SearchSynonyms.Update(synonym);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var synonym = await _context.SearchSynonyms.FindAsync(new object[] { id }, cancellationToken);
        if (synonym != null)
        {
            _context.SearchSynonyms.Remove(synonym);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
