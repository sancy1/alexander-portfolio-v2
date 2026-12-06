using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Services.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.Recommendations;

public class MentorService : IMentorService
{
    private readonly IMentorRepository _mentorRepository;
    private readonly EventPublisher _eventPublisher;

    public MentorService(IMentorRepository mentorRepository, EventPublisher eventPublisher)
    {
        _mentorRepository = mentorRepository;
        _eventPublisher = eventPublisher;
    }

    public async Task<IEnumerable<Mentor>> GetAllAsync()
    {
        return await _mentorRepository.GetAllAsync();
    }

    public async Task<Mentor?> GetByIdAsync(Guid id)
    {
        return await _mentorRepository.GetByIdAsync(id);
    }

    public async Task<Mentor> CreateAsync(Mentor mentor)
    {
        var created = await _mentorRepository.CreateAsync(mentor);
        await _eventPublisher.PublishRecommendationEventAsync("mentor", "created", created, created.Id);
        return created;
    }

    public async Task<Mentor> UpdateAsync(Mentor mentor)
    {
        var updated = await _mentorRepository.UpdateAsync(mentor);
        await _eventPublisher.PublishRecommendationEventAsync("mentor", "updated", updated, updated.Id);
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _mentorRepository.DeleteAsync(id);
        if (result)
        {
            await _eventPublisher.PublishRecommendationEventAsync("mentor", "deleted", new { id }, id);
        }
        return result;
    }
}
