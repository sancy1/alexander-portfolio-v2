using ProfessionalNetworkService.Application.Interfaces;
using ProfessionalNetworkService.Application.Interfaces.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Services;
using ProfessionalNetworkService.Infrastructure.Services.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.CareerMatrix;

public class SkillService : ISkillService
{
    private readonly ISkillRepository _skillRepository;
    private readonly EventPublisher _eventPublisher;
    private readonly ISearchIndexPublisher _searchIndex;

    public SkillService(ISkillRepository skillRepository, EventPublisher eventPublisher, ISearchIndexPublisher searchIndex)
    {
        _skillRepository = skillRepository;
        _eventPublisher = eventPublisher;
        _searchIndex = searchIndex;
    }

    public async Task<IEnumerable<Skill>> GetAllAsync()
    {
        return await _skillRepository.GetAllAsync();
    }

    public async Task<Skill?> GetByIdAsync(Guid id)
    {
        return await _skillRepository.GetByIdAsync(id);
    }

    public async Task<Skill> CreateAsync(Skill skill)
    {
        var created = await _skillRepository.CreateAsync(skill);
        await _eventPublisher.PublishCareerMatrixEventAsync("skill", "created", created, created.Id);
        await _searchIndex.PublishAsync("create", "skill", created.Id, CareerSearchPayloads.ToSkillPayload(created));
        return created;
    }

    public async Task<Skill> UpdateAsync(Skill skill)
    {
        var updated = await _skillRepository.UpdateAsync(skill);
        await _eventPublisher.PublishCareerMatrixEventAsync("skill", "updated", updated, updated.Id);
        await _searchIndex.PublishAsync("update", "skill", updated.Id, CareerSearchPayloads.ToSkillPayload(updated));
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _skillRepository.DeleteAsync(id);
        if (result)
        {
            await _eventPublisher.PublishCareerMatrixEventAsync("skill", "deleted", new { id }, id);
            await _searchIndex.PublishAsync("delete", "skill", id, null);
        }
        return result;
    }
}
