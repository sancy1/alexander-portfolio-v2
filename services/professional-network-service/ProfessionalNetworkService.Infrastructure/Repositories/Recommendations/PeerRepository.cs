using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.Recommendations;

public class PeerRepository : IPeerRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public PeerRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Peer>> GetAllAsync()
    {
        return await _context.Peers
            .Include(p => p.Person)
            .Where(p => p.Status == "published")
            .OrderBy(p => p.SortOrder)
            .ToListAsync();
    }

    public async Task<Peer?> GetByIdAsync(Guid id)
    {
        return await _context.Peers
            .Include(p => p.Person)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<Peer> CreateAsync(Peer peer)
    {
        peer.Id = Guid.NewGuid();
        peer.CreatedAt = DateTime.UtcNow;
        peer.UpdatedAt = DateTime.UtcNow;
        _context.Peers.Add(peer);
        await _context.SaveChangesAsync();
        return peer;
    }

    public async Task<Peer> UpdateAsync(Peer peer)
    {
        peer.UpdatedAt = DateTime.UtcNow;
        _context.Peers.Update(peer);
        await _context.SaveChangesAsync();
        return peer;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var peer = await _context.Peers.FindAsync(id);
        if (peer == null) return false;
        
        _context.Peers.Remove(peer);
        await _context.SaveChangesAsync();
        return true;
    }
}
