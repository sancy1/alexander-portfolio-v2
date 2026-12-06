using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;

public interface IMentorRepository
{
    Task<IEnumerable<Mentor>> GetAllAsync();
    Task<Mentor?> GetByIdAsync(Guid id);
    Task<Mentor> CreateAsync(Mentor mentor);
    Task<Mentor> UpdateAsync(Mentor mentor);
    Task<bool> DeleteAsync(Guid id);
}
