using ProfessionalNetworkService.Domain.Entities.CareerMatrix;

namespace ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;

public interface ISkillGroupRepository
{
    Task<IEnumerable<SkillGroup>> GetAllAsync();
    Task<SkillGroup?> GetByIdAsync(Guid id);
    Task<SkillGroup> CreateAsync(SkillGroup skillGroup);
    Task<SkillGroup> UpdateAsync(SkillGroup skillGroup);
    Task<bool> DeleteAsync(Guid id);
}
