using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.CareerMatrix;

public class ExperienceRepository : IExperienceRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public ExperienceRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Experience>> GetAllAsync()
    {
        return await _context.Experiences
            .Where(e => e.IsActive)
            .OrderByDescending(e => e.PeriodStart)
            .ToListAsync();
    }

    public async Task<Experience?> GetByIdAsync(Guid id)
    {
        return await _context.Experiences.FindAsync(id);
    }

    public async Task<Experience> CreateAsync(Experience experience)
    {
        experience.Id = Guid.NewGuid();
        experience.CreatedAt = DateTime.UtcNow;
        experience.UpdatedAt = DateTime.UtcNow;
        _context.Experiences.Add(experience);
        await _context.SaveChangesAsync();
        return experience;
    }

    public async Task<Experience> UpdateAsync(Experience experience)
    {
        experience.UpdatedAt = DateTime.UtcNow;
        _context.Experiences.Update(experience);
        await _context.SaveChangesAsync();
        return experience;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var experience = await _context.Experiences.FindAsync(id);
        if (experience == null) return false;
        
        experience.IsActive = false;
        experience.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return true;
    }
}
