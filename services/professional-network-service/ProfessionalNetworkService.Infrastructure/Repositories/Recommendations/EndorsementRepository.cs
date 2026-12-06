using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.Recommendations;

public class EndorsementRepository : IEndorsementRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public EndorsementRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Endorsement>> GetAllAsync()
    {
        return await _context.Endorsements
            .OrderByDescending(e => e.Score)
            .ToListAsync();
    }

    public async Task<Endorsement?> GetByIdAsync(Guid id)
    {
        return await _context.Endorsements.FindAsync(id);
    }

    public async Task<Endorsement?> GetBySkillNameAsync(string skillName)
    {
        return await _context.Endorsements
            .FirstOrDefaultAsync(e => e.SkillName == skillName);
    }

    public async Task<Endorsement> CreateAsync(Endorsement endorsement)
    {
        endorsement.Id = Guid.NewGuid();
        endorsement.CreatedAt = DateTime.UtcNow;
        endorsement.UpdatedAt = DateTime.UtcNow;
        _context.Endorsements.Add(endorsement);
        await _context.SaveChangesAsync();
        return endorsement;
    }

    public async Task<Endorsement> UpdateAsync(Endorsement endorsement)
    {
        endorsement.UpdatedAt = DateTime.UtcNow;
        _context.Endorsements.Update(endorsement);
        await _context.SaveChangesAsync();
        return endorsement;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var endorsement = await _context.Endorsements.FindAsync(id);
        if (endorsement == null) return false;
        
        _context.Endorsements.Remove(endorsement);
        await _context.SaveChangesAsync();
        return true;
    }
}
