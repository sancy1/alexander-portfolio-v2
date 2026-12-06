using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.DTOs.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;

namespace ProfessionalNetworkService.API.Controllers.CareerMatrix;

[ApiController]
[Route("api/career-matrix/certifications")]
[EnableRateLimiting("api")]
public class CertificationsController : ControllerBase
{
    private readonly ICertificationService _certificationService;

    public CertificationsController(ICertificationService certificationService)
    {
        _certificationService = certificationService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CertificationDto>>> GetAll()
    {
        var certifications = await _certificationService.GetAllAsync();
        var dtos = certifications.Select(c => new CertificationDto
        {
            Id = c.Id,
            Title = c.Title,
            Issuer = c.Issuer,
            IssuedDate = c.IssuedDate,
            CredentialUrl = c.CredentialUrl,
            CredentialId = c.CredentialId,
            Type = c.Type,
            Mark = c.Mark,
            Tone = c.Tone,
            SortOrder = c.SortOrder,
            IsActive = c.IsActive
        });
        return Ok(dtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<CertificationDto>> GetById(Guid id)
    {
        var certification = await _certificationService.GetByIdAsync(id);
        if (certification == null) return NotFound();

        var dto = new CertificationDto
        {
            Id = certification.Id,
            Title = certification.Title,
            Issuer = certification.Issuer,
            IssuedDate = certification.IssuedDate,
            CredentialUrl = certification.CredentialUrl,
            CredentialId = certification.CredentialId,
            Type = certification.Type,
            Mark = certification.Mark,
            Tone = certification.Tone,
            SortOrder = certification.SortOrder,
            IsActive = certification.IsActive
        };
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<CertificationDto>> Create([FromBody] CertificationDto dto)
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
        if (string.IsNullOrWhiteSpace(dto.Issuer))
        {
            return BadRequest("Issuer is required");
        }
        if (dto.Issuer.Length > 100)
        {
            return BadRequest("Issuer must not exceed 100 characters");
        }
        if (dto.IssuedDate == default)
        {
            return BadRequest("Issued date is required");
        }
        if (!string.IsNullOrWhiteSpace(dto.CredentialUrl) && dto.CredentialUrl.Length > 500)
        {
            return BadRequest("Credential URL must not exceed 500 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.CredentialId) && dto.CredentialId.Length > 100)
        {
            return BadRequest("Credential ID must not exceed 100 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Type))
        {
            return BadRequest("Type is required");
        }
        if (dto.Type.Length > 50)
        {
            return BadRequest("Type must not exceed 50 characters");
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

        var certification = new Certification
        {
            Title = dto.Title.Trim(),
            Issuer = dto.Issuer.Trim(),
            IssuedDate = dto.IssuedDate,
            CredentialUrl = dto.CredentialUrl?.Trim(),
            CredentialId = dto.CredentialId?.Trim(),
            Type = dto.Type.Trim(),
            Mark = dto.Mark.Trim(),
            Tone = dto.Tone.Trim(),
            SortOrder = dto.SortOrder,
            IsActive = dto.IsActive
        };

        var created = await _certificationService.CreateAsync(certification);
        var createdDto = new CertificationDto
        {
            Id = created.Id,
            Title = created.Title,
            Issuer = created.Issuer,
            IssuedDate = created.IssuedDate,
            CredentialUrl = created.CredentialUrl,
            CredentialId = created.CredentialId,
            Type = created.Type,
            Mark = created.Mark,
            Tone = created.Tone,
            SortOrder = created.SortOrder,
            IsActive = created.IsActive
        };
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, createdDto);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<CertificationDto>> Update(Guid id, [FromBody] CertificationDto dto)
    {
        var existing = await _certificationService.GetByIdAsync(id);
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
        if (string.IsNullOrWhiteSpace(dto.Issuer))
        {
            return BadRequest("Issuer is required");
        }
        if (dto.Issuer.Length > 100)
        {
            return BadRequest("Issuer must not exceed 100 characters");
        }
        if (dto.IssuedDate == default)
        {
            return BadRequest("Issued date is required");
        }
        if (!string.IsNullOrWhiteSpace(dto.CredentialUrl) && dto.CredentialUrl.Length > 500)
        {
            return BadRequest("Credential URL must not exceed 500 characters");
        }
        if (!string.IsNullOrWhiteSpace(dto.CredentialId) && dto.CredentialId.Length > 100)
        {
            return BadRequest("Credential ID must not exceed 100 characters");
        }
        if (string.IsNullOrWhiteSpace(dto.Type))
        {
            return BadRequest("Type is required");
        }
        if (dto.Type.Length > 50)
        {
            return BadRequest("Type must not exceed 50 characters");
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

        existing.Title = dto.Title.Trim();
        existing.Issuer = dto.Issuer.Trim();
        existing.IssuedDate = dto.IssuedDate;
        existing.CredentialUrl = dto.CredentialUrl?.Trim();
        existing.CredentialId = dto.CredentialId?.Trim();
        existing.Type = dto.Type.Trim();
        existing.Mark = dto.Mark.Trim();
        existing.Tone = dto.Tone.Trim();
        existing.SortOrder = dto.SortOrder;
        existing.IsActive = dto.IsActive;

        var updated = await _certificationService.UpdateAsync(existing);
        var updatedDto = new CertificationDto
        {
            Id = updated.Id,
            Title = updated.Title,
            Issuer = updated.Issuer,
            IssuedDate = updated.IssuedDate,
            CredentialUrl = updated.CredentialUrl,
            CredentialId = updated.CredentialId,
            Type = updated.Type,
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
        var result = await _certificationService.DeleteAsync(id);
        if (!result) return NotFound();
        return NoContent();
    }
}
