using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.Recommendations;

public class MentorRepository : IMentorRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public MentorRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Mentor>> GetAllAsync()
    {
        return await _context.Mentors
            .Include(m => m.Person)
            .Where(m => m.Status == "published")
            .OrderBy(m => m.SortOrder)
            .ToListAsync();
    }

    public async Task<Mentor?> GetByIdAsync(Guid id)
    {
        return await _context.Mentors
            .Include(m => m.Person)
            .FirstOrDefaultAsync(m => m.Id == id);
    }

    public async Task<Mentor> CreateAsync(Mentor mentor)
    {
        mentor.Id = Guid.NewGuid();
        mentor.CreatedAt = DateTime.UtcNow;
        mentor.UpdatedAt = DateTime.UtcNow;
        _context.Mentors.Add(mentor);
        await _context.SaveChangesAsync();
        return mentor;
    }

    public async Task<Mentor> UpdateAsync(Mentor mentor)
    {
        mentor.UpdatedAt = DateTime.UtcNow;
        _context.Mentors.Update(mentor);
        await _context.SaveChangesAsync();
        return mentor;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var mentor = await _context.Mentors.FindAsync(id);
        if (mentor == null) return false;
        
        _context.Mentors.Remove(mentor);
        await _context.SaveChangesAsync();
        return true;
    }
}
