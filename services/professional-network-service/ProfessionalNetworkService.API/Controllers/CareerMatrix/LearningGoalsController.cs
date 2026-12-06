using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.DTOs.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;

namespace ProfessionalNetworkService.API.Controllers.CareerMatrix;

[ApiController]
[Route("api/career-matrix/learning-goals")]
[EnableRateLimiting("api")]
public class LearningGoalsController : ControllerBase
{
    private readonly ILearningGoalService _learningGoalService;

    public LearningGoalsController(ILearningGoalService learningGoalService)
    {
        _learningGoalService = learningGoalService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<LearningGoalDto>>> GetAll()
    {
        var learningGoals = await _learningGoalService.GetAllAsync();
        var dtos = learningGoals.Select(lg => new LearningGoalDto
        {
            Id = lg.Id,
            Title = lg.Title,
            Description = lg.Description,
            Icon = lg.Icon,
            Tone = lg.Tone,
            Status = lg.Status,
            SortOrder = lg.SortOrder,
            IsActive = lg.IsActive
        });
        return Ok(dtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<LearningGoalDto>> GetById(Guid id)
    {
        var learningGoal = await _learningGoalService.GetByIdAsync(id);
        if (learningGoal == null) return NotFound();

        var dto = new LearningGoalDto
        {
            Id = learningGoal.Id,
            Title = learningGoal.Title,
            Description = learningGoal.Description,
            Icon = learningGoal.Icon,
            Tone = learningGoal.Tone,
            Status = learningGoal.Status,
            SortOrder = learningGoal.SortOrder,
            IsActive = learningGoal.IsActive
        };
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<LearningGoalDto>> Create([FromBody] LearningGoalDto dto)
    {
        // Input validation
        if (string.IsNullOrWhiteSpace(dto.Title))
        {
            return BadRequest("Title is required");
        }
        if (dto.Title.Length > 200)
        {
            return BadRequest("Title must not exceed 200 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Description) && dto.Description.Length > 1000)
        {
            return BadRequest("Description must not exceed 1000 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Icon) && dto.Icon.Length > 50)
        {
            return BadRequest("Icon must not exceed 50 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Tone))
        {
            return BadRequest("Tone is required");
        }
        if (dto.Tone.Length > 50)
        {
            return BadRequest("Tone must not exceed 50 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Status))
        {
            return BadRequest("Status is required");
        }
        if (dto.Status.Length > 50)
        {
            return BadRequest("Status must not exceed 50 characters");
        }
        if (dto.SortOrder < 0)
        {
            return BadRequest("Sort order must be non-negative");
        }

        var learningGoal = new LearningGoal
        {
            Title = dto.Title.Trim(),
            Description = dto.Description?.Trim(),
            Icon = dto.Icon?.Trim(),
            Tone = dto.Tone.Trim(),
            Status = dto.Status.Trim(),
            SortOrder = dto.SortOrder,
            IsActive = dto.IsActive
        };

        var created = await _learningGoalService.CreateAsync(learningGoal);
        var createdDto = new LearningGoalDto
        {
            Id = created.Id,
            Title = created.Title,
            Description = created.Description,
            Icon = created.Icon,
            Tone = created.Tone,
            Status = created.Status,
            SortOrder = created.SortOrder,
            IsActive = created.IsActive
        };
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, createdDto);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<LearningGoalDto>> Update(Guid id, [FromBody] LearningGoalDto dto)
    {
        var existing = await _learningGoalService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        // Input validation
        if (string.IsNullOrWhiteSpace(dto.Title))
        {
            return BadRequest("Title is required");
        }
        if (dto.Title.Length > 200)
        {
            return BadRequest("Title must not exceed 200 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Description) && dto.Description.Length > 1000)
        {
            return BadRequest("Description must not exceed 1000 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Icon) && dto.Icon.Length > 50)
        {
            return BadRequest("Icon must not exceed 50 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Tone))
        {
            return BadRequest("Tone is required");
        }
        if (dto.Tone.Length > 50)
        {
            return BadRequest("Tone must not exceed 50 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Status))
        {
            return BadRequest("Status is required");
        }
        if (dto.Status.Length > 50)
        {
            return BadRequest("Status must not exceed 50 characters");
        }
        if (dto.SortOrder < 0)
        {
            return BadRequest("Sort order must be non-negative");
        }

        existing.Title = dto.Title.Trim();
        existing.Description = dto.Description?.Trim();
        existing.Icon = dto.Icon?.Trim();
        existing.Tone = dto.Tone.Trim();
        existing.Status = dto.Status.Trim();
        existing.SortOrder = dto.SortOrder;
        existing.IsActive = dto.IsActive;

        var updated = await _learningGoalService.UpdateAsync(existing);
        var updatedDto = new LearningGoalDto
        {
            Id = updated.Id,
            Title = updated.Title,
            Description = updated.Description,
            Icon = updated.Icon,
            Tone = updated.Tone,
            Status = updated.Status,
            SortOrder = updated.SortOrder,
            IsActive = updated.IsActive
        };
        return Ok(updatedDto);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _learningGoalService.DeleteAsync(id);
        if (!result) return NotFound();
        return NoContent();
    }
}
