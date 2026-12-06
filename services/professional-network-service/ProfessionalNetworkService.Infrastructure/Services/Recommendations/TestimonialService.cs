using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Services.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.Recommendations;

public class TestimonialService : ITestimonialService
{
    private readonly ITestimonialRepository _testimonialRepository;
    private readonly EventPublisher _eventPublisher;

    public TestimonialService(ITestimonialRepository testimonialRepository, EventPublisher eventPublisher)
    {
        _testimonialRepository = testimonialRepository;
        _eventPublisher = eventPublisher;
    }

    public async Task<IEnumerable<Testimonial>> GetAllAsync()
    {
        return await _testimonialRepository.GetAllAsync();
    }

    public async Task<Testimonial?> GetByIdAsync(Guid id)
    {
        return await _testimonialRepository.GetByIdAsync(id);
    }

    public async Task<Testimonial> CreateAsync(Testimonial testimonial)
    {
        var created = await _testimonialRepository.CreateAsync(testimonial);
        await _eventPublisher.PublishRecommendationEventAsync("testimonial", "created", created, created.Id);
        return created;
    }

    public async Task<Testimonial> UpdateAsync(Testimonial testimonial)
    {
        var updated = await _testimonialRepository.UpdateAsync(testimonial);
        await _eventPublisher.PublishRecommendationEventAsync("testimonial", "updated", updated, updated.Id);
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _testimonialRepository.DeleteAsync(id);
        if (result)
        {
            await _eventPublisher.PublishRecommendationEventAsync("testimonial", "deleted", new { id }, id);
        }
        return result;
    }
}
