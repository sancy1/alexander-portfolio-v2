using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.DTOs.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.API.Controllers.Recommendations;

[ApiController]
[Route("api/recommendations/endorsements")]
[EnableRateLimiting("api")]
public class EndorsementsController : ControllerBase
{
    private readonly IEndorsementService _endorsementService;

    public EndorsementsController(IEndorsementService endorsementService)
    {
        _endorsementService = endorsementService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<EndorsementDto>>> GetAll()
    {
        var endorsements = await _endorsementService.GetAllAsync();
        var dtos = endorsements.Select(e => new EndorsementDto
        {
            Id = e.Id,
            SkillName = e.SkillName,
            Score = e.Score,
            EndorsementCount = e.EndorsementCount,
            UpdatedAt = e.UpdatedAt
        });
        return Ok(dtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<EndorsementDto>> GetById(Guid id)
    {
        var endorsement = await _endorsementService.GetByIdAsync(id);
        if (endorsement == null) return NotFound();

        var dto = new EndorsementDto
        {
            Id = endorsement.Id,
            SkillName = endorsement.SkillName,
            Score = endorsement.Score,
            EndorsementCount = endorsement.EndorsementCount,
            UpdatedAt = endorsement.UpdatedAt
        };
        return Ok(dto);
    }

    [HttpGet("by-skill/{skillName}")]
    public async Task<ActionResult<EndorsementDto>> GetBySkillName(string skillName)
    {
        var endorsement = await _endorsementService.GetBySkillNameAsync(skillName);
        if (endorsement == null) return NotFound();

        var dto = new EndorsementDto
        {
            Id = endorsement.Id,
            SkillName = endorsement.SkillName,
            Score = endorsement.Score,
            EndorsementCount = endorsement.EndorsementCount,
            UpdatedAt = endorsement.UpdatedAt
        };
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<EndorsementDto>> Create([FromBody] EndorsementDto dto)
    {
        // Input validation
        if (string.IsNullOrWhiteSpace(dto.SkillName))
        {
            return BadRequest("Skill name is required");
        }
        if (dto.SkillName.Length > 100)
        {
            return BadRequest("Skill name must not exceed 100 characters");
        }
        if (dto.Score < 0 || dto.Score > 100)
        {
            return BadRequest("Score must be between 0 and 100");
        }
        if (dto.EndorsementCount < 0)
        {
            return BadRequest("Endorsement count must be non-negative");
        }

        var endorsement = new Endorsement
        {
            SkillName = dto.SkillName.Trim(),
            Score = dto.Score,
            EndorsementCount = dto.EndorsementCount
        };

        var created = await _endorsementService.CreateAsync(endorsement);
        var createdDto = new EndorsementDto
        {
            Id = created.Id,
            SkillName = created.SkillName,
            Score = created.Score,
            EndorsementCount = created.EndorsementCount,
            UpdatedAt = created.UpdatedAt
        };
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, createdDto);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<EndorsementDto>> Update(Guid id, [FromBody] EndorsementDto dto)
    {
        var existing = await _endorsementService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        // Input validation
        if (string.IsNullOrWhiteSpace(dto.SkillName))
        {
            return BadRequest("Skill name is required");
        }
        if (dto.SkillName.Length > 100)
        {
            return BadRequest("Skill name must not exceed 100 characters");
        }
        if (dto.Score < 0 || dto.Score > 100)
        {
            return BadRequest("Score must be between 0 and 100");
        }
        if (dto.EndorsementCount < 0)
        {
            return BadRequest("Endorsement count must be non-negative");
        }

        existing.SkillName = dto.SkillName.Trim();
        existing.Score = dto.Score;
        existing.EndorsementCount = dto.EndorsementCount;

        var updated = await _endorsementService.UpdateAsync(existing);
        var updatedDto = new EndorsementDto
        {
            Id = updated.Id,
            SkillName = updated.SkillName,
            Score = updated.Score,
            EndorsementCount = updated.EndorsementCount,
            UpdatedAt = updated.UpdatedAt
        };
        return Ok(updatedDto);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _endorsementService.DeleteAsync(id);
        if (!result) return NotFound();
        return NoContent();
    }
}
