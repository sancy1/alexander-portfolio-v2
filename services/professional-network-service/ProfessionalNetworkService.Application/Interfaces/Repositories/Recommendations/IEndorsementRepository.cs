using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;

public interface IEndorsementRepository
{
    Task<IEnumerable<Endorsement>> GetAllAsync();
    Task<Endorsement?> GetByIdAsync(Guid id);
    Task<Endorsement?> GetBySkillNameAsync(string skillName);
    Task<Endorsement> CreateAsync(Endorsement endorsement);
    Task<Endorsement> UpdateAsync(Endorsement endorsement);
    Task<bool> DeleteAsync(Guid id);
}
