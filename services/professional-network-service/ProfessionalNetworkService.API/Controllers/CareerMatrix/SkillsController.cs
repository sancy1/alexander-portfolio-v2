using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.DTOs.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;

namespace ProfessionalNetworkService.API.Controllers.CareerMatrix;

[ApiController]
[Route("api/career-matrix/skills")]
[EnableRateLimiting("api")]
public class SkillsController : ControllerBase
{
    private readonly ISkillService _skillService;

    public SkillsController(ISkillService skillService)
    {
        _skillService = skillService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<SkillDto>>> GetAll()
    {
        var skills = await _skillService.GetAllAsync();
        var dtos = skills.Select(s => new SkillDto
        {
            Id = s.Id,
            Name = s.Name,
            Mark = s.Mark,
            Tone = s.Tone,
            SkillGroupId = s.SkillGroupId,
            SortOrder = s.SortOrder,
            IsActive = s.IsActive
        });
        return Ok(dtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<SkillDto>> GetById(Guid id)
    {
        var skill = await _skillService.GetByIdAsync(id);
        if (skill == null) return NotFound();

        var dto = new SkillDto
        {
            Id = skill.Id,
            Name = skill.Name,
            Mark = skill.Mark,
            Tone = skill.Tone,
            SkillGroupId = skill.SkillGroupId,
            SortOrder = skill.SortOrder,
            IsActive = skill.IsActive
        };
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<SkillDto>> Create([FromBody] SkillDto dto)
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
        if (dto.SkillGroupId == Guid.Empty)
        {
            return BadRequest("Skill group ID is required");
        }
        if (dto.SortOrder < 0)
        {
            return BadRequest("Sort order must be non-negative");
        }

        var skill = new Skill
        {
            Name = dto.Name.Trim(),
            Mark = dto.Mark.Trim(),
            Tone = dto.Tone.Trim(),
            SkillGroupId = dto.SkillGroupId,
            SortOrder = dto.SortOrder,
            IsActive = dto.IsActive
        };

        var created = await _skillService.CreateAsync(skill);
        var createdDto = new SkillDto
        {
            Id = created.Id,
            Name = created.Name,
            Mark = created.Mark,
            Tone = created.Tone,
            SkillGroupId = created.SkillGroupId,
            SortOrder = created.SortOrder,
            IsActive = created.IsActive
        };
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, createdDto);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<SkillDto>> Update(Guid id, [FromBody] SkillDto dto)
    {
        var existing = await _skillService.GetByIdAsync(id);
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
        if (dto.SkillGroupId == Guid.Empty)
        {
            return BadRequest("Skill group ID is required");
        }
        if (dto.SortOrder < 0)
        {
            return BadRequest("Sort order must be non-negative");
        }

        existing.Name = dto.Name.Trim();
        existing.Mark = dto.Mark.Trim();
        existing.Tone = dto.Tone.Trim();
        existing.SkillGroupId = dto.SkillGroupId;
        existing.SortOrder = dto.SortOrder;
        existing.IsActive = dto.IsActive;

        var updated = await _skillService.UpdateAsync(existing);
        var updatedDto = new SkillDto
        {
            Id = updated.Id,
            Name = updated.Name,
            Mark = updated.Mark,
            Tone = updated.Tone,
            SkillGroupId = updated.SkillGroupId,
            SortOrder = updated.SortOrder,
            IsActive = updated.IsActive
        };
        return Ok(updatedDto);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _skillService.DeleteAsync(id);
        if (!result) return NotFound();
        return NoContent();
    }
}
