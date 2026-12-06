using ProfessionalNetworkService.Domain.Entities.CareerMatrix;

namespace ProfessionalNetworkService.Application.Interfaces.CareerMatrix;

public interface IExperienceService
{
    Task<IEnumerable<Experience>> GetAllAsync();
    Task<Experience?> GetByIdAsync(Guid id);
    Task<Experience> CreateAsync(Experience experience);
    Task<Experience> UpdateAsync(Experience experience);
    Task<bool> DeleteAsync(Guid id);
}
