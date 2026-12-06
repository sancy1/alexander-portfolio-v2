using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.Recommendations;

public class TestimonialRepository : ITestimonialRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public TestimonialRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Testimonial>> GetAllAsync()
    {
        return await _context.Testimonials
            .Include(t => t.Person)
            .Where(t => t.Status == "published")
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();
    }

    public async Task<Testimonial?> GetByIdAsync(Guid id)
    {
        return await _context.Testimonials
            .Include(t => t.Person)
            .FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task<Testimonial> CreateAsync(Testimonial testimonial)
    {
        testimonial.Id = Guid.NewGuid();
        testimonial.CreatedAt = DateTime.UtcNow;
        testimonial.UpdatedAt = DateTime.UtcNow;
        _context.Testimonials.Add(testimonial);
        await _context.SaveChangesAsync();
        return testimonial;
    }

    public async Task<Testimonial> UpdateAsync(Testimonial testimonial)
    {
        testimonial.UpdatedAt = DateTime.UtcNow;
        _context.Testimonials.Update(testimonial);
        await _context.SaveChangesAsync();
        return testimonial;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var testimonial = await _context.Testimonials.FindAsync(id);
        if (testimonial == null) return false;
        
        _context.Testimonials.Remove(testimonial);
        await _context.SaveChangesAsync();
        return true;
    }
}
