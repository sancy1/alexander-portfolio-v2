using ProfessionalNetworkService.Domain.Entities.CareerMatrix;

namespace ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;

public interface ISkillRepository
{
    Task<IEnumerable<Skill>> GetAllAsync();
    Task<Skill?> GetByIdAsync(Guid id);
    Task<Skill> CreateAsync(Skill skill);
    Task<Skill> UpdateAsync(Skill skill);
    Task<bool> DeleteAsync(Guid id);
}
