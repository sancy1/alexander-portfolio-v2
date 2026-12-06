using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.DTOs.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;

namespace ProfessionalNetworkService.API.Controllers.CareerMatrix;

[ApiController]
[Route("api/career-matrix/skill-groups")]
[EnableRateLimiting("api")]
public class SkillGroupsController : ControllerBase
{
    private readonly ISkillGroupService _skillGroupService;

    public SkillGroupsController(ISkillGroupService skillGroupService)
    {
        _skillGroupService = skillGroupService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<SkillGroupDto>>> GetAll()
    {
        var skillGroups = await _skillGroupService.GetAllAsync();
        var dtos = skillGroups.Select(sg => new SkillGroupDto
        {
            Id = sg.Id,
            Name = sg.Name,
            SortOrder = sg.SortOrder,
            IsActive = sg.IsActive,
            Skills = sg.Skills.Select(s => new SkillDto
            {
                Id = s.Id,
                Name = s.Name,
                Mark = s.Mark,
                Tone = s.Tone,
                SkillGroupId = s.SkillGroupId,
                SortOrder = s.SortOrder,
                IsActive = s.IsActive
            }).ToList()
        });
        return Ok(dtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<SkillGroupDto>> GetById(Guid id)
    {
        var skillGroup = await _skillGroupService.GetByIdAsync(id);
        if (skillGroup == null) return NotFound();

        var dto = new SkillGroupDto
        {
            Id = skillGroup.Id,
            Name = skillGroup.Name,
            SortOrder = skillGroup.SortOrder,
            IsActive = skillGroup.IsActive,
            Skills = skillGroup.Skills.Select(s => new SkillDto
            {
                Id = s.Id,
                Name = s.Name,
                Mark = s.Mark,
                Tone = s.Tone,
                SkillGroupId = s.SkillGroupId,
                SortOrder = s.SortOrder,
                IsActive = s.IsActive
            }).ToList()
        };
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<SkillGroupDto>> Create([FromBody] SkillGroupDto dto)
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
        if (dto.SortOrder < 0)
        {
            return BadRequest("Sort order must be non-negative");
        }

        var skillGroup = new SkillGroup
        {
            Name = dto.Name.Trim(),
            SortOrder = dto.SortOrder,
            IsActive = dto.IsActive
        };

        var created = await _skillGroupService.CreateAsync(skillGroup);
        var createdDto = new SkillGroupDto
        {
            Id = created.Id,
            Name = created.Name,
            SortOrder = created.SortOrder,
            IsActive = created.IsActive,
            Skills = new List<SkillDto>()
        };
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, createdDto);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<SkillGroupDto>> Update(Guid id, [FromBody] SkillGroupDto dto)
    {
        var existing = await _skillGroupService.GetByIdAsync(id);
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
        if (dto.SortOrder < 0)
        {
            return BadRequest("Sort order must be non-negative");
        }

        existing.Name = dto.Name.Trim();
        existing.SortOrder = dto.SortOrder;
        existing.IsActive = dto.IsActive;

        var updated = await _skillGroupService.UpdateAsync(existing);
        var updatedDto = new SkillGroupDto
        {
            Id = updated.Id,
            Name = updated.Name,
            SortOrder = updated.SortOrder,
            IsActive = updated.IsActive,
            Skills = updated.Skills.Select(s => new SkillDto
            {
                Id = s.Id,
                Name = s.Name,
                Mark = s.Mark,
                Tone = s.Tone,
                SkillGroupId = s.SkillGroupId,
                SortOrder = s.SortOrder,
                IsActive = s.IsActive
            }).ToList()
        };
        return Ok(updatedDto);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _skillGroupService.DeleteAsync(id);
        if (!result) return NotFound();
        return NoContent();
    }
}
