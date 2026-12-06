using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.DTOs.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.API.Controllers.Recommendations;

[ApiController]
[Route("api/recommendations/mentors")]
[EnableRateLimiting("api")]
public class MentorsController : ControllerBase
{
    private readonly IMentorService _mentorService;

    public MentorsController(IMentorService mentorService)
    {
        _mentorService = mentorService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<MentorDto>>> GetAll()
    {
        var mentors = await _mentorService.GetAllAsync();
        var dtos = mentors.Select(m => new MentorDto
        {
            Id = m.Id,
            Person = new PersonDto
            {
                Id = m.Person?.Id ?? Guid.Empty,
                Name = m.Person?.Name ?? string.Empty,
                Role = m.Person?.Role ?? string.Empty,
                Company = m.Person?.Company,
                AvatarUrl = m.Person?.AvatarUrl,
                LinkedInUrl = m.Person?.LinkedInUrl
            },
            MentorSince = m.MentorSince,
            FocusArea = m.FocusArea,
            Bio = m.Bio,
            Quote = m.Quote,
            SortOrder = m.SortOrder
        });
        return Ok(dtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<MentorDto>> GetById(Guid id)
    {
        var mentor = await _mentorService.GetByIdAsync(id);
        if (mentor == null) return NotFound();

        var dto = new MentorDto
        {
            Id = mentor.Id,
            Person = new PersonDto
            {
                Id = mentor.Person?.Id ?? Guid.Empty,
                Name = mentor.Person?.Name ?? string.Empty,
                Role = mentor.Person?.Role ?? string.Empty,
                Company = mentor.Person?.Company,
                AvatarUrl = mentor.Person?.AvatarUrl,
                LinkedInUrl = mentor.Person?.LinkedInUrl
            },
            MentorSince = mentor.MentorSince,
            FocusArea = mentor.FocusArea,
            Bio = mentor.Bio,
            Quote = mentor.Quote,
            SortOrder = mentor.SortOrder
        };
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<MentorDto>> Create([FromBody] MentorDto dto)
    {
        // Input validation
        if (dto.Person == null || dto.Person.Id == Guid.Empty)
        {
            return BadRequest("Person ID is required");
        }
        if (dto.MentorSince < 0)
        {
            return BadRequest("Mentor since must be non-negative");
        }
        if (string.IsNullOrWhiteSpace(dto.FocusArea))
        {
            return BadRequest("Focus area is required");
        }
        if (dto.FocusArea.Length > 200)
        {
            return BadRequest("Focus area must not exceed 200 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Bio) && dto.Bio.Length > 1000)
        {
            return BadRequest("Bio must not exceed 1000 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Quote) && dto.Quote.Length > 500)
        {
            return BadRequest("Quote must not exceed 500 characters");
        }
        if (dto.SortOrder < 0)
        {
            return BadRequest("Sort order must be non-negative");
        }

        var mentor = new Mentor
        {
            PersonId = dto.Person.Id,
            MentorSince = dto.MentorSince,
            FocusArea = dto.FocusArea.Trim(),
            Bio = dto.Bio?.Trim(),
            Quote = dto.Quote?.Trim(),
            SortOrder = dto.SortOrder,
            Status = "published"
        };

        var created = await _mentorService.CreateAsync(mentor);
        var createdDto = new MentorDto
        {
            Id = created.Id,
            Person = new PersonDto
            {
                Id = created.Person?.Id ?? Guid.Empty,
                Name = created.Person?.Name ?? string.Empty,
                Role = created.Person?.Role ?? string.Empty,
                Company = created.Person?.Company,
                AvatarUrl = created.Person?.AvatarUrl,
                LinkedInUrl = created.Person?.LinkedInUrl
            },
            MentorSince = created.MentorSince,
            FocusArea = created.FocusArea,
            Bio = created.Bio,
            Quote = created.Quote,
            SortOrder = created.SortOrder
        };
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, createdDto);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<MentorDto>> Update(Guid id, [FromBody] MentorDto dto)
    {
        var existing = await _mentorService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        // Input validation
        if (dto.Person == null || dto.Person.Id == Guid.Empty)
        {
            return BadRequest("Person ID is required");
        }
        if (dto.MentorSince < 0)
        {
            return BadRequest("Mentor since must be non-negative");
        }
        if (string.IsNullOrWhiteSpace(dto.FocusArea))
        {
            return BadRequest("Focus area is required");
        }
        if (dto.FocusArea.Length > 200)
        {
            return BadRequest("Focus area must not exceed 200 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Bio) && dto.Bio.Length > 1000)
        {
            return BadRequest("Bio must not exceed 1000 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.Quote) && dto.Quote.Length > 500)
        {
            return BadRequest("Quote must not exceed 500 characters");
        }
        if (dto.SortOrder < 0)
        {
            return BadRequest("Sort order must be non-negative");
        }

        existing.PersonId = dto.Person.Id;
        existing.MentorSince = dto.MentorSince;
        existing.FocusArea = dto.FocusArea.Trim();
        existing.Bio = dto.Bio?.Trim();
        existing.Quote = dto.Quote?.Trim();
        existing.SortOrder = dto.SortOrder;

        var updated = await _mentorService.UpdateAsync(existing);
        var updatedDto = new MentorDto
        {
            Id = updated.Id,
            Person = new PersonDto
            {
                Id = updated.Person?.Id ?? Guid.Empty,
                Name = updated.Person?.Name ?? string.Empty,
                Role = updated.Person?.Role ?? string.Empty,
                Company = updated.Person?.Company,
                AvatarUrl = updated.Person?.AvatarUrl,
                LinkedInUrl = updated.Person?.LinkedInUrl
            },
            MentorSince = updated.MentorSince,
            FocusArea = updated.FocusArea,
            Bio = updated.Bio,
            Quote = updated.Quote,
            SortOrder = updated.SortOrder
        };
        return Ok(updatedDto);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _mentorService.DeleteAsync(id);
        if (!result) return NotFound();
        return NoContent();
    }
}
