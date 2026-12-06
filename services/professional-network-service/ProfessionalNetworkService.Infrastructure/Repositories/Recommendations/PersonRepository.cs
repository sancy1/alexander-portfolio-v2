using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.Recommendations;

public class PersonRepository : IPersonRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public PersonRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Person>> GetAllAsync()
    {
        return await _context.People.ToListAsync();
    }

    public async Task<Person?> GetByIdAsync(Guid id)
    {
        return await _context.People.FindAsync(id);
    }

    public async Task<Person> CreateAsync(Person person)
    {
        person.Id = Guid.NewGuid();
        person.CreatedAt = DateTime.UtcNow;
        person.UpdatedAt = DateTime.UtcNow;
        _context.People.Add(person);
        await _context.SaveChangesAsync();
        return person;
    }

    public async Task<Person> UpdateAsync(Person person)
    {
        person.UpdatedAt = DateTime.UtcNow;
        _context.People.Update(person);
        await _context.SaveChangesAsync();
        return person;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var person = await _context.People.FindAsync(id);
        if (person == null) return false;
        
        _context.People.Remove(person);
        await _context.SaveChangesAsync();
        return true;
    }
}
