using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.DTOs.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.API.Controllers.Recommendations;

[ApiController]
[Route("api/recommendations/people")]
[EnableRateLimiting("api")]
public class PeopleController : ControllerBase
{
    private readonly IPersonService _personService;

    public PeopleController(IPersonService personService)
    {
        _personService = personService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<PersonDto>>> GetAll()
    {
        var people = await _personService.GetAllAsync();
        var dtos = people.Select(p => new PersonDto
        {
            Id = p.Id,
            Name = p.Name,
            Role = p.Role,
            Company = p.Company,
            AvatarUrl = p.AvatarUrl,
            LinkedInUrl = p.LinkedInUrl
        });
        return Ok(dtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<PersonDto>> GetById(Guid id)
    {
        var person = await _personService.GetByIdAsync(id);
        if (person == null) return NotFound();

        var dto = new PersonDto
        {
            Id = person.Id,
            Name = person.Name,
            Role = person.Role,
            Company = person.Company,
            AvatarUrl = person.AvatarUrl,
            LinkedInUrl = person.LinkedInUrl
        };
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PersonDto>> Create([FromBody] PersonDto dto)
    {
        // Input validation
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            return BadRequest("Name is required");
        }
        if (dto.Name.Length > 100)
        {
            return BadRequest("Name must not exceed 100 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Role))
        {
            return BadRequest("Role is required");
        }
        if (dto.Role.Length > 100)
        {
            return BadRequest("Role must not exceed 100 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Company) && dto.Company.Length > 100)
        {
            return BadRequest("Company must not exceed 100 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.AvatarUrl) && dto.AvatarUrl.Length > 500)
        {
            return BadRequest("Avatar URL must not exceed 500 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.LinkedInUrl) && dto.LinkedInUrl.Length > 500)
        {
            return BadRequest("LinkedIn URL must not exceed 500 characters");
        }

        var person = new Person
        {
            Name = dto.Name.Trim(),
            Role = dto.Role.Trim(),
            Company = dto.Company?.Trim(),
            AvatarUrl = dto.AvatarUrl?.Trim(),
            LinkedInUrl = dto.LinkedInUrl?.Trim()
        };

        var created = await _personService.CreateAsync(person);
        var createdDto = new PersonDto
        {
            Id = created.Id,
            Name = created.Name,
            Role = created.Role,
            Company = created.Company,
            AvatarUrl = created.AvatarUrl,
            LinkedInUrl = created.LinkedInUrl
        };
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, createdDto);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PersonDto>> Update(Guid id, [FromBody] PersonDto dto)
    {
        var existing = await _personService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        // Input validation
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            return BadRequest("Name is required");
        }
        if (dto.Name.Length > 100)
        {
            return BadRequest("Name must not exceed 100 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Role))
        {
            return BadRequest("Role is required");
        }
        if (dto.Role.Length > 100)
        {
            return BadRequest("Role must not exceed 100 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Company) && dto.Company.Length > 100)
        {
            return BadRequest("Company must not exceed 100 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.AvatarUrl) && dto.AvatarUrl.Length > 500)
        {
            return BadRequest("Avatar URL must not exceed 500 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.LinkedInUrl) && dto.LinkedInUrl.Length > 500)
        {
            return BadRequest("LinkedIn URL must not exceed 500 characters");
        }

        existing.Name = dto.Name.Trim();
        existing.Role = dto.Role.Trim();
        existing.Company = dto.Company?.Trim();
        existing.AvatarUrl = dto.AvatarUrl?.Trim();
        existing.LinkedInUrl = dto.LinkedInUrl?.Trim();

        var updated = await _personService.UpdateAsync(existing);
        var updatedDto = new PersonDto
        {
            Id = updated.Id,
            Name = updated.Name,
            Role = updated.Role,
            Company = updated.Company,
            AvatarUrl = updated.AvatarUrl,
            LinkedInUrl = updated.LinkedInUrl
        };
        return Ok(updatedDto);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _personService.DeleteAsync(id);
        if (!result) return NotFound();
        return NoContent();
    }
}
