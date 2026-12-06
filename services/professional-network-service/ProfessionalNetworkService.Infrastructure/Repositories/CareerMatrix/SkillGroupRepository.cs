using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.CareerMatrix;

public class SkillGroupRepository : ISkillGroupRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public SkillGroupRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<SkillGroup>> GetAllAsync()
    {
        return await _context.SkillGroups
            .Include(g => g.Skills)
            .Where(g => g.IsActive)
            .OrderBy(g => g.SortOrder)
            .ToListAsync();
    }

    public async Task<SkillGroup?> GetByIdAsync(Guid id)
    {
        return await _context.SkillGroups
            .Include(g => g.Skills)
            .FirstOrDefaultAsync(g => g.Id == id);
    }

    public async Task<SkillGroup> CreateAsync(SkillGroup skillGroup)
    {
        skillGroup.Id = Guid.NewGuid();
        skillGroup.CreatedAt = DateTime.UtcNow;
        skillGroup.UpdatedAt = DateTime.UtcNow;
        _context.SkillGroups.Add(skillGroup);
        await _context.SaveChangesAsync();
        return skillGroup;
    }

    public async Task<SkillGroup> UpdateAsync(SkillGroup skillGroup)
    {
        skillGroup.UpdatedAt = DateTime.UtcNow;
        _context.SkillGroups.Update(skillGroup);
        await _context.SaveChangesAsync();
        return skillGroup;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var skillGroup = await _context.SkillGroups.FindAsync(id);
        if (skillGroup == null) return false;
        
        skillGroup.IsActive = false;
        skillGroup.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return true;
    }
}
