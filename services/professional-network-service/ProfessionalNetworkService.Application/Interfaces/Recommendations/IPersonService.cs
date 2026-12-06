using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.Application.Interfaces.Recommendations;

public interface IPersonService
{
    Task<IEnumerable<Person>> GetAllAsync();
    Task<Person?> GetByIdAsync(Guid id);
    Task<Person> CreateAsync(Person person);
    Task<Person> UpdateAsync(Person person);
    Task<bool> DeleteAsync(Guid id);
}
