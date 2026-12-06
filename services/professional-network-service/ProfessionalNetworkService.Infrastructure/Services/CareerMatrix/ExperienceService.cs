using ProfessionalNetworkService.Application.Interfaces;
using ProfessionalNetworkService.Application.Interfaces.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Services;
using ProfessionalNetworkService.Infrastructure.Services.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.CareerMatrix;

public class ExperienceService : IExperienceService
{
    private readonly IExperienceRepository _experienceRepository;
    private readonly EventPublisher _eventPublisher;
    private readonly ISearchIndexPublisher _searchIndex;

    public ExperienceService(IExperienceRepository experienceRepository, EventPublisher eventPublisher, ISearchIndexPublisher searchIndex)
    {
        _experienceRepository = experienceRepository;
        _eventPublisher = eventPublisher;
        _searchIndex = searchIndex;
    }

    public async Task<IEnumerable<Experience>> GetAllAsync()
    {
        return await _experienceRepository.GetAllAsync();
    }

    public async Task<Experience?> GetByIdAsync(Guid id)
    {
        return await _experienceRepository.GetByIdAsync(id);
    }

    public async Task<Experience> CreateAsync(Experience experience)
    {
        var created = await _experienceRepository.CreateAsync(experience);
        await _eventPublisher.PublishCareerMatrixEventAsync("experience", "created", created, created.Id);
        await _searchIndex.PublishAsync("create", "experience", created.Id, CareerSearchPayloads.ToExperiencePayload(created));
        return created;
    }

    public async Task<Experience> UpdateAsync(Experience experience)
    {
        var updated = await _experienceRepository.UpdateAsync(experience);
        await _eventPublisher.PublishCareerMatrixEventAsync("experience", "updated", updated, updated.Id);
        await _searchIndex.PublishAsync("update", "experience", updated.Id, CareerSearchPayloads.ToExperiencePayload(updated));
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _experienceRepository.DeleteAsync(id);
        if (result)
        {
            await _eventPublisher.PublishCareerMatrixEventAsync("experience", "deleted", new { id }, id);
            await _searchIndex.PublishAsync("delete", "experience", id, null);
        }
        return result;
    }
}
