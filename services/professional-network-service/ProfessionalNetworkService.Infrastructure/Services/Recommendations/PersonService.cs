using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Services.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.Recommendations;

public class PersonService : IPersonService
{
    private readonly IPersonRepository _personRepository;
    private readonly EventPublisher _eventPublisher;

    public PersonService(IPersonRepository personRepository, EventPublisher eventPublisher)
    {
        _personRepository = personRepository;
        _eventPublisher = eventPublisher;
    }

    public async Task<IEnumerable<Person>> GetAllAsync()
    {
        return await _personRepository.GetAllAsync();
    }

    public async Task<Person?> GetByIdAsync(Guid id)
    {
        return await _personRepository.GetByIdAsync(id);
    }

    public async Task<Person> CreateAsync(Person person)
    {
        var created = await _personRepository.CreateAsync(person);
        await _eventPublisher.PublishRecommendationEventAsync("person", "created", created, created.Id);
        return created;
    }

    public async Task<Person> UpdateAsync(Person person)
    {
        var updated = await _personRepository.UpdateAsync(person);
        await _eventPublisher.PublishRecommendationEventAsync("person", "updated", updated, updated.Id);
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _personRepository.DeleteAsync(id);
        if (result)
        {
            await _eventPublisher.PublishRecommendationEventAsync("person", "deleted", new { id }, id);
        }
        return result;
    }
}
