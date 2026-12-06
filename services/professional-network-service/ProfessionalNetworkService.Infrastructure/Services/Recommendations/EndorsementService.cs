using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Services.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.Recommendations;

public class EndorsementService : IEndorsementService
{
    private readonly IEndorsementRepository _endorsementRepository;
    private readonly EventPublisher _eventPublisher;

    public EndorsementService(IEndorsementRepository endorsementRepository, EventPublisher eventPublisher)
    {
        _endorsementRepository = endorsementRepository;
        _eventPublisher = eventPublisher;
    }

    public async Task<IEnumerable<Endorsement>> GetAllAsync()
    {
        return await _endorsementRepository.GetAllAsync();
    }

    public async Task<Endorsement?> GetByIdAsync(Guid id)
    {
        return await _endorsementRepository.GetByIdAsync(id);
    }

    public async Task<Endorsement?> GetBySkillNameAsync(string skillName)
    {
        return await _endorsementRepository.GetBySkillNameAsync(skillName);
    }

    public async Task<Endorsement> CreateAsync(Endorsement endorsement)
    {
        var created = await _endorsementRepository.CreateAsync(endorsement);
        await _eventPublisher.PublishRecommendationEventAsync("endorsement", "created", created, created.Id);
        return created;
    }

    public async Task<Endorsement> UpdateAsync(Endorsement endorsement)
    {
        var updated = await _endorsementRepository.UpdateAsync(endorsement);
        await _eventPublisher.PublishRecommendationEventAsync("endorsement", "updated", updated, updated.Id);
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _endorsementRepository.DeleteAsync(id);
        if (result)
        {
            await _eventPublisher.PublishRecommendationEventAsync("endorsement", "deleted", new { id }, id);
        }
        return result;
    }
}
