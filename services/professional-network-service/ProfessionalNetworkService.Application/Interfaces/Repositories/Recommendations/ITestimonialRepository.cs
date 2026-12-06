using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;

public interface ITestimonialRepository
{
    Task<IEnumerable<Testimonial>> GetAllAsync();
    Task<Testimonial?> GetByIdAsync(Guid id);
    Task<Testimonial> CreateAsync(Testimonial testimonial);
    Task<Testimonial> UpdateAsync(Testimonial testimonial);
    Task<bool> DeleteAsync(Guid id);
}
