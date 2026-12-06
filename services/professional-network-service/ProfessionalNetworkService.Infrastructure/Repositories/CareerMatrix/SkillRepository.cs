using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.CareerMatrix;

public class SkillRepository : ISkillRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public SkillRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Skill>> GetAllAsync()
    {
        return await _context.Skills
            .Include(s => s.SkillGroup)
            .Where(s => s.IsActive)
            .OrderBy(s => s.SortOrder)
            .ToListAsync();
    }

    public async Task<Skill?> GetByIdAsync(Guid id)
    {
        return await _context.Skills
            .Include(s => s.SkillGroup)
            .FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<Skill> CreateAsync(Skill skill)
    {
        skill.Id = Guid.NewGuid();
        skill.CreatedAt = DateTime.UtcNow;
        skill.UpdatedAt = DateTime.UtcNow;
        _context.Skills.Add(skill);
        await _context.SaveChangesAsync();
        return skill;
    }

    public async Task<Skill> UpdateAsync(Skill skill)
    {
        skill.UpdatedAt = DateTime.UtcNow;
        _context.Skills.Update(skill);
        await _context.SaveChangesAsync();
        return skill;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var skill = await _context.Skills.FindAsync(id);
        if (skill == null) return false;
        
        skill.IsActive = false;
        skill.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return true;
    }
}
