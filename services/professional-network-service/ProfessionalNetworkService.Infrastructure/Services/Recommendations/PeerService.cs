using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Services.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.Recommendations;

public class PeerService : IPeerService
{
    private readonly IPeerRepository _peerRepository;
    private readonly EventPublisher _eventPublisher;

    public PeerService(IPeerRepository peerRepository, EventPublisher eventPublisher)
    {
        _peerRepository = peerRepository;
        _eventPublisher = eventPublisher;
    }

    public async Task<IEnumerable<Peer>> GetAllAsync()
    {
        return await _peerRepository.GetAllAsync();
    }

    public async Task<Peer?> GetByIdAsync(Guid id)
    {
        return await _peerRepository.GetByIdAsync(id);
    }

    public async Task<Peer> CreateAsync(Peer peer)
    {
        var created = await _peerRepository.CreateAsync(peer);
        await _eventPublisher.PublishRecommendationEventAsync("peer", "created", created, created.Id);
        return created;
    }

    public async Task<Peer> UpdateAsync(Peer peer)
    {
        var updated = await _peerRepository.UpdateAsync(peer);
        await _eventPublisher.PublishRecommendationEventAsync("peer", "updated", updated, updated.Id);
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _peerRepository.DeleteAsync(id);
        if (result)
        {
            await _eventPublisher.PublishRecommendationEventAsync("peer", "deleted", new { id }, id);
        }
        return result;
    }
}
