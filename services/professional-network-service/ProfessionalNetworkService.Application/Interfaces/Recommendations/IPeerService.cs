using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.Application.Interfaces.Recommendations;

public interface IPeerService
{
    Task<IEnumerable<Peer>> GetAllAsync();
    Task<Peer?> GetByIdAsync(Guid id);
    Task<Peer> CreateAsync(Peer peer);
    Task<Peer> UpdateAsync(Peer peer);
    Task<bool> DeleteAsync(Guid id);
}
