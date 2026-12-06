using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.DTOs.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;
using System.Text.Json;

namespace ProfessionalNetworkService.API.Controllers.CareerMatrix;

[ApiController]
[Route("api/career-matrix/experiences")]
[EnableRateLimiting("api")]
public class ExperiencesController : ControllerBase
{
    private readonly IExperienceService _experienceService;

    public ExperiencesController(IExperienceService experienceService)
    {
        _experienceService = experienceService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ExperienceDto>>> GetAll()
    {
        var experiences = await _experienceService.GetAllAsync();
        var dtos = experiences.Select(e => new ExperienceDto
        {
            Id = e.Id,
            Role = e.Role,
            Company = e.Company,
            PeriodStart = e.PeriodStart,
            PeriodEnd = e.PeriodEnd,
            Location = e.Location,
            Description = e.Description,
            Bullets = string.IsNullOrEmpty(e.Bullets) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(e.Bullets) ?? new List<string>(),
            Tags = string.IsNullOrEmpty(e.Tags) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(e.Tags) ?? new List<string>(),
            Mark = e.Mark,
            Tone = e.Tone,
            SortOrder = e.SortOrder,
            IsActive = e.IsActive
        });
        return Ok(dtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ExperienceDto>> GetById(Guid id)
    {
        var experience = await _experienceService.GetByIdAsync(id);
        if (experience == null) return NotFound();

        var dto = new ExperienceDto
        {
            Id = experience.Id,
            Role = experience.Role,
            Company = experience.Company,
            PeriodStart = experience.PeriodStart,
            PeriodEnd = experience.PeriodEnd,
            Location = experience.Location,
            Description = experience.Description,
            Bullets = string.IsNullOrEmpty(experience.Bullets) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(experience.Bullets) ?? new List<string>(),
            Tags = string.IsNullOrEmpty(experience.Tags) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(experience.Tags) ?? new List<string>(),
            Mark = experience.Mark,
            Tone = experience.Tone,
            SortOrder = experience.SortOrder,
            IsActive = experience.IsActive
        };
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ExperienceDto>> Create([FromBody] ExperienceDto dto)
    {
        // Input validation
        if (string.IsNullOrWhiteSpace(dto.Role))
        {
            return BadRequest("Role is required");
        }
        if (dto.Role.Length > 100)
        {
            return BadRequest("Role must not exceed 100 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Company))
        {
            return BadRequest("Company is required");
        }
        if (dto.Company.Length > 100)
        {
            return BadRequest("Company must not exceed 100 characters");
        }
        if (dto.PeriodStart == default)
        {
            return BadRequest("Period start is required");
        }
        if (dto.PeriodEnd.HasValue && dto.PeriodEnd.Value == default)
        {
            return BadRequest("Period end must be a valid date");
        }
        if (!string.IsNullOrWhiteSpace(dto.Location) && dto.Location.Length > 100)
        {
            return BadRequest("Location must not exceed 100 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Description) && dto.Description.Length > 2000)
        {
            return BadRequest("Description must not exceed 2000 characters");
        }
        if (dto.Bullets != null && dto.Bullets.Count > 20)
        {
            return BadRequest("Bullets must not exceed 20 items");
        }
        if (dto.Tags != null && dto.Tags.Count > 20)
        {
            return BadRequest("Tags must not exceed 20 items");
        }
        if (string.IsNullOrWhiteSpace(dto.Mark))
        {
            return BadRequest("Mark is required");
        }
        if (dto.Mark.Length > 10)
        {
            return BadRequest("Mark must not exceed 10 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Tone))
        {
            return BadRequest("Tone is required");
        }
        if (dto.Tone.Length > 50)
        {
            return BadRequest("Tone must not exceed 50 characters");
        }
        if (dto.SortOrder < 0)
        {
            return BadRequest("Sort order must be non-negative");
        }

        var experience = new Experience
        {
            Role = dto.Role.Trim(),
            Company = dto.Company.Trim(),
            PeriodStart = dto.PeriodStart,
            PeriodEnd = dto.PeriodEnd,
            Location = dto.Location?.Trim(),
            Description = dto.Description?.Trim(),
            Bullets = JsonSerializer.Serialize(dto.Bullets ?? new List<string>()),
            Tags = JsonSerializer.Serialize(dto.Tags ?? new List<string>()),
            Mark = dto.Mark.Trim(),
            Tone = dto.Tone.Trim(),
            SortOrder = dto.SortOrder,
            IsActive = dto.IsActive
        };

        var created = await _experienceService.CreateAsync(experience);
        var createdDto = new ExperienceDto
        {
            Id = created.Id,
            Role = created.Role,
            Company = created.Company,
            PeriodStart = created.PeriodStart,
            PeriodEnd = created.PeriodEnd,
            Location = created.Location,
            Description = created.Description,
            Bullets = string.IsNullOrEmpty(created.Bullets) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(created.Bullets) ?? new List<string>(),
            Tags = string.IsNullOrEmpty(created.Tags) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(created.Tags) ?? new List<string>(),
            Mark = created.Mark,
            Tone = created.Tone,
            SortOrder = created.SortOrder,
            IsActive = created.IsActive
        };
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, createdDto);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ExperienceDto>> Update(Guid id, [FromBody] ExperienceDto dto)
    {
        var existing = await _experienceService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        // Input validation
        if (string.IsNullOrWhiteSpace(dto.Role))
        {
            return BadRequest("Role is required");
        }
        if (dto.Role.Length > 100)
        {
            return BadRequest("Role must not exceed 100 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Company))
        {
            return BadRequest("Company is required");
        }
        if (dto.Company.Length > 100)
        {
            return BadRequest("Company must not exceed 100 characters");
        }
        if (dto.PeriodStart == default)
        {
            return BadRequest("Period start is required");
        }
        if (dto.PeriodEnd.HasValue && dto.PeriodEnd.Value == default)
        {
            return BadRequest("Period end must be a valid date");
        }
        if (!string.IsNullOrWhiteSpace(dto.Location) && dto.Location.Length > 100)
        {
            return BadRequest("Location must not exceed 100 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Description) && dto.Description.Length > 2000)
        {
            return BadRequest("Description must not exceed 2000 characters");
        }
        if (dto.Bullets != null && dto.Bullets.Count > 20)
        {
            return BadRequest("Bullets must not exceed 20 items");
        }
        if (dto.Tags != null && dto.Tags.Count > 20)
        {
            return BadRequest("Tags must not exceed 20 items");
        }
        if (string.IsNullOrWhiteSpace(dto.Mark))
        {
            return BadRequest("Mark is required");
        }
        if (dto.Mark.Length > 10)
        {
            return BadRequest("Mark must not exceed 10 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Tone))
        {
            return BadRequest("Tone is required");
        }
        if (dto.Tone.Length > 50)
        {
            return BadRequest("Tone must not exceed 50 characters");
        }
        if (dto.SortOrder < 0)
        {
            return BadRequest("Sort order must be non-negative");
        }

        existing.Role = dto.Role.Trim();
        existing.Company = dto.Company.Trim();
        existing.PeriodStart = dto.PeriodStart;
        existing.PeriodEnd = dto.PeriodEnd;
        existing.Location = dto.Location?.Trim();
        existing.Description = dto.Description?.Trim();
        existing.Bullets = JsonSerializer.Serialize(dto.Bullets ?? new List<string>());
        existing.Tags = JsonSerializer.Serialize(dto.Tags ?? new List<string>());
        existing.Mark = dto.Mark.Trim();
        existing.Tone = dto.Tone.Trim();
        existing.SortOrder = dto.SortOrder;
        existing.IsActive = dto.IsActive;

        var updated = await _experienceService.UpdateAsync(existing);
        var updatedDto = new ExperienceDto
        {
            Id = updated.Id,
            Role = updated.Role,
            Company = updated.Company,
            PeriodStart = updated.PeriodStart,
            PeriodEnd = updated.PeriodEnd,
            Location = updated.Location,
            Description = updated.Description,
            Bullets = string.IsNullOrEmpty(updated.Bullets) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(updated.Bullets) ?? new List<string>(),
            Tags = string.IsNullOrEmpty(updated.Tags) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(updated.Tags) ?? new List<string>(),
            Mark = updated.Mark,
            Tone = updated.Tone,
            SortOrder = updated.SortOrder,
            IsActive = updated.IsActive
        };
        return Ok(updatedDto);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _experienceService.DeleteAsync(id);
        if (!result) return NotFound();
        return NoContent();
    }
}
