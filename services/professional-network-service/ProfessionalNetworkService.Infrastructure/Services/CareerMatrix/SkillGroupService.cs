using ProfessionalNetworkService.Application.Interfaces.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Services.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.CareerMatrix;

public class SkillGroupService : ISkillGroupService
{
    private readonly ISkillGroupRepository _skillGroupRepository;
    private readonly EventPublisher _eventPublisher;

    public SkillGroupService(ISkillGroupRepository skillGroupRepository, EventPublisher eventPublisher)
    {
        _skillGroupRepository = skillGroupRepository;
        _eventPublisher = eventPublisher;
    }

    public async Task<IEnumerable<SkillGroup>> GetAllAsync()
    {
        return await _skillGroupRepository.GetAllAsync();
    }

    public async Task<SkillGroup?> GetByIdAsync(Guid id)
    {
        return await _skillGroupRepository.GetByIdAsync(id);
    }

    public async Task<SkillGroup> CreateAsync(SkillGroup skillGroup)
    {
        var created = await _skillGroupRepository.CreateAsync(skillGroup);
        await _eventPublisher.PublishCareerMatrixEventAsync("skill-group", "created", created, created.Id);
        return created;
    }

    public async Task<SkillGroup> UpdateAsync(SkillGroup skillGroup)
    {
        var updated = await _skillGroupRepository.UpdateAsync(skillGroup);
        await _eventPublisher.PublishCareerMatrixEventAsync("skill-group", "updated", updated, updated.Id);
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _skillGroupRepository.DeleteAsync(id);
        if (result)
        {
            await _eventPublisher.PublishCareerMatrixEventAsync("skill-group", "deleted", new { id }, id);
        }
        return result;
    }
}
