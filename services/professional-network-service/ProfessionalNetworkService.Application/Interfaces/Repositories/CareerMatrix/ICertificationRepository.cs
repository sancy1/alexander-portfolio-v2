using ProfessionalNetworkService.Domain.Entities.CareerMatrix;

namespace ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;

public interface ICertificationRepository
{
    Task<IEnumerable<Certification>> GetAllAsync();
    Task<Certification?> GetByIdAsync(Guid id);
    Task<Certification> CreateAsync(Certification certification);
    Task<Certification> UpdateAsync(Certification certification);
    Task<bool> DeleteAsync(Guid id);
}
