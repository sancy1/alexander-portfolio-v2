using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.DTOs.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.API.Controllers.Recommendations;

[ApiController]
[Route("api/recommendations/peers")]
[EnableRateLimiting("api")]
public class PeersController : ControllerBase
{
    private readonly IPeerService _peerService;

    public PeersController(IPeerService peerService)
    {
        _peerService = peerService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<PeerDto>>> GetAll()
    {
        var peers = await _peerService.GetAllAsync();
        var dtos = peers.Select(p => new PeerDto
        {
            Id = p.Id,
            Person = new PersonDto
            {
                Id = p.Person?.Id ?? Guid.Empty,
                Name = p.Person?.Name ?? string.Empty,
                Role = p.Person?.Role ?? string.Empty,
                Company = p.Person?.Company,
                AvatarUrl = p.Person?.AvatarUrl,
                LinkedInUrl = p.Person?.LinkedInUrl
            },
            ProjectsTogether = p.ProjectsTogether,
            Quote = p.Quote,
            SortOrder = p.SortOrder
        });
        return Ok(dtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<PeerDto>> GetById(Guid id)
    {
        var peer = await _peerService.GetByIdAsync(id);
        if (peer == null) return NotFound();

        var dto = new PeerDto
        {
            Id = peer.Id,
            Person = new PersonDto
            {
                Id = peer.Person?.Id ?? Guid.Empty,
                Name = peer.Person?.Name ?? string.Empty,
                Role = peer.Person?.Role ?? string.Empty,
                Company = peer.Person?.Company,
                AvatarUrl = peer.Person?.AvatarUrl,
                LinkedInUrl = peer.Person?.LinkedInUrl
            },
            ProjectsTogether = peer.ProjectsTogether,
            Quote = peer.Quote,
            SortOrder = peer.SortOrder
        };
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PeerDto>> Create([FromBody] PeerDto dto)
    {
        // Input validation
        if (dto.Person == null || dto.Person.Id == Guid.Empty)
        {
            return BadRequest("Person ID is required");
        }
        if (dto.ProjectsTogether < 0)
        {
            return BadRequest("Projects together must be non-negative");
        }
        if (!string.IsNullOrWhiteSpace(dto.Quote) && dto.Quote.Length > 500)
        {
            return BadRequest("Quote must not exceed 500 characters");
        }
        if (dto.SortOrder < 0)
        {
            return BadRequest("Sort order must be non-negative");
        }

        var peer = new Peer
        {
            PersonId = dto.Person.Id,
            ProjectsTogether = dto.ProjectsTogether,
            Quote = dto.Quote?.Trim(),
            SortOrder = dto.SortOrder,
            Status = "published"
        };

        var created = await _peerService.CreateAsync(peer);
        var createdDto = new PeerDto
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
            ProjectsTogether = created.ProjectsTogether,
            Quote = created.Quote,
            SortOrder = created.SortOrder
        };
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, createdDto);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PeerDto>> Update(Guid id, [FromBody] PeerDto dto)
    {
        var existing = await _peerService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        // Input validation
        if (dto.Person == null || dto.Person.Id == Guid.Empty)
        {
            return BadRequest("Person ID is required");
        }
        if (dto.ProjectsTogether < 0)
        {
            return BadRequest("Projects together must be non-negative");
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
        existing.ProjectsTogether = dto.ProjectsTogether;
        existing.Quote = dto.Quote?.Trim();
        existing.SortOrder = dto.SortOrder;

        var updated = await _peerService.UpdateAsync(existing);
        var updatedDto = new PeerDto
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
            ProjectsTogether = updated.ProjectsTogether,
            Quote = updated.Quote,
            SortOrder = updated.SortOrder
        };
        return Ok(updatedDto);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _peerService.DeleteAsync(id);
        if (!result) return NotFound();
        return NoContent();
    }
}
