using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.CareerMatrix;

public class CertificationRepository : ICertificationRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public CertificationRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Certification>> GetAllAsync()
    {
        return await _context.Certifications
            .Where(c => c.IsActive)
            .OrderByDescending(c => c.IssuedDate)
            .ToListAsync();
    }

    public async Task<Certification?> GetByIdAsync(Guid id)
    {
        return await _context.Certifications.FindAsync(id);
    }

    public async Task<Certification> CreateAsync(Certification certification)
    {
        certification.Id = Guid.NewGuid();
        certification.CreatedAt = DateTime.UtcNow;
        certification.UpdatedAt = DateTime.UtcNow;
        _context.Certifications.Add(certification);
        await _context.SaveChangesAsync();
        return certification;
    }

    public async Task<Certification> UpdateAsync(Certification certification)
    {
        certification.UpdatedAt = DateTime.UtcNow;
        _context.Certifications.Update(certification);
        await _context.SaveChangesAsync();
        return certification;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var certification = await _context.Certifications.FindAsync(id);
        if (certification == null) return false;
        
        certification.IsActive = false;
        certification.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return true;
    }
}
