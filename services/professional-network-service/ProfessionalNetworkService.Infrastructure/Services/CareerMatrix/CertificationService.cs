using ProfessionalNetworkService.Application.Interfaces;
using ProfessionalNetworkService.Application.Interfaces.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Services;
using ProfessionalNetworkService.Infrastructure.Services.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.CareerMatrix;

public class CertificationService : ICertificationService
{
    private readonly ICertificationRepository _certificationRepository;
    private readonly EventPublisher _eventPublisher;
    private readonly ISearchIndexPublisher _searchIndex;

    public CertificationService(ICertificationRepository certificationRepository, EventPublisher eventPublisher, ISearchIndexPublisher searchIndex)
    {
        _certificationRepository = certificationRepository;
        _eventPublisher = eventPublisher;
        _searchIndex = searchIndex;
    }

    public async Task<IEnumerable<Certification>> GetAllAsync()
    {
        return await _certificationRepository.GetAllAsync();
    }

    public async Task<Certification?> GetByIdAsync(Guid id)
    {
        return await _certificationRepository.GetByIdAsync(id);
    }

    public async Task<Certification> CreateAsync(Certification certification)
    {
        var created = await _certificationRepository.CreateAsync(certification);
        await _eventPublisher.PublishCareerMatrixEventAsync("certification", "created", created, created.Id);
        await _searchIndex.PublishAsync("create", "certification", created.Id, CareerSearchPayloads.ToCertificationPayload(created));
        return created;
    }

    public async Task<Certification> UpdateAsync(Certification certification)
    {
        var updated = await _certificationRepository.UpdateAsync(certification);
        await _eventPublisher.PublishCareerMatrixEventAsync("certification", "updated", updated, updated.Id);
        await _searchIndex.PublishAsync("update", "certification", updated.Id, CareerSearchPayloads.ToCertificationPayload(updated));
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _certificationRepository.DeleteAsync(id);
        if (result)
        {
            await _eventPublisher.PublishCareerMatrixEventAsync("certification", "deleted", new { id }, id);
            await _searchIndex.PublishAsync("delete", "certification", id, null);
        }
        return result;
    }
}
