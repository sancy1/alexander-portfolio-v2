using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.DTOs.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.API.Controllers.Recommendations;

[ApiController]
[Route("api/recommendations/testimonials")]
[EnableRateLimiting("api")]
public class TestimonialsController : ControllerBase
{
    private readonly ITestimonialService _testimonialService;

    public TestimonialsController(ITestimonialService testimonialService)
    {
        _testimonialService = testimonialService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<TestimonialDto>>> GetAll()
    {
        var testimonials = await _testimonialService.GetAllAsync();
        var dtos = testimonials.Select(t => new TestimonialDto
        {
            Id = t.Id,
            Person = new PersonDto
            {
                Id = t.Person?.Id ?? Guid.Empty,
                Name = t.Person?.Name ?? string.Empty,
                Role = t.Person?.Role ?? string.Empty,
                Company = t.Person?.Company,
                AvatarUrl = t.Person?.AvatarUrl,
                LinkedInUrl = t.Person?.LinkedInUrl
            },
            Rating = t.Rating,
            Body = t.Body,
            CreatedAt = t.CreatedAt
        });
        return Ok(dtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<TestimonialDto>> GetById(Guid id)
    {
        var testimonial = await _testimonialService.GetByIdAsync(id);
        if (testimonial == null) return NotFound();

        var dto = new TestimonialDto
        {
            Id = testimonial.Id,
            Person = new PersonDto
            {
                Id = testimonial.Person?.Id ?? Guid.Empty,
                Name = testimonial.Person?.Name ?? string.Empty,
                Role = testimonial.Person?.Role ?? string.Empty,
                Company = testimonial.Person?.Company,
                AvatarUrl = testimonial.Person?.AvatarUrl,
                LinkedInUrl = testimonial.Person?.LinkedInUrl
            },
            Rating = testimonial.Rating,
            Body = testimonial.Body,
            CreatedAt = testimonial.CreatedAt
        };
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<TestimonialDto>> Create([FromBody] TestimonialDto dto)
    {
        // Input validation
        if (dto.Person == null || dto.Person.Id == Guid.Empty)
        {
            return BadRequest("Person ID is required");
        }
        if (dto.Rating < 1 || dto.Rating > 5)
        {
            return BadRequest("Rating must be between 1 and 5");
        }
        if (string.IsNullOrWhiteSpace(dto.Body))
        {
            return BadRequest("Body is required");
        }
        if (dto.Body.Length > 2000)
        {
            return BadRequest("Body must not exceed 2000 characters");
        }

        var testimonial = new Testimonial
        {
            PersonId = dto.Person.Id,
            Rating = dto.Rating,
            Body = dto.Body.Trim(),
            Status = "published" // Admin-created testimonials are auto-published
        };

        var created = await _testimonialService.CreateAsync(testimonial);
        var createdDto = new TestimonialDto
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
            Rating = created.Rating,
            Body = created.Body,
            CreatedAt = created.CreatedAt
        };
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, createdDto);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<TestimonialDto>> Update(Guid id, [FromBody] TestimonialDto dto)
    {
        var existing = await _testimonialService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        // Input validation
        if (dto.Person == null || dto.Person.Id == Guid.Empty)
        {
            return BadRequest("Person ID is required");
        }
        if (dto.Rating < 1 || dto.Rating > 5)
        {
            return BadRequest("Rating must be between 1 and 5");
        }
        if (string.IsNullOrWhiteSpace(dto.Body))
        {
            return BadRequest("Body is required");
        }
        if (dto.Body.Length > 2000)
        {
            return BadRequest("Body must not exceed 2000 characters");
        }

        existing.PersonId = dto.Person.Id;
        existing.Rating = dto.Rating;
        existing.Body = dto.Body.Trim();

        var updated = await _testimonialService.UpdateAsync(existing);
        var updatedDto = new TestimonialDto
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
            Rating = updated.Rating,
            Body = updated.Body,
            CreatedAt = updated.CreatedAt
        };
        return Ok(updatedDto);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _testimonialService.DeleteAsync(id);
        if (!result) return NotFound();
        return NoContent();
    }
}
