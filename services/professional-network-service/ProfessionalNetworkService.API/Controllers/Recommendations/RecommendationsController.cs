using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.DTOs.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.API.Controllers.Recommendations;

[ApiController]
[Route("api/recommendations")]
[EnableRateLimiting("api")]
public class RecommendationsController : ControllerBase
{
    private readonly IRecommendationService _recommendationService;
    private readonly IPersonService _personService;

    public RecommendationsController(IRecommendationService recommendationService, IPersonService personService)
    {
        _recommendationService = recommendationService;
        _personService = personService;
    }

    [HttpGet]
    public async Task<ActionResult<RecommendationListResponseDto>> GetAll(
        [FromQuery] string? category = null, 
        [FromQuery] string? sort = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        // Validate pagination parameters
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100; // Max page size

        var recommendations = await _recommendationService.GetAllAsync(category, sort, page, pageSize);
        var counts = await _recommendationService.GetCountsAsync();
        var featured = await _recommendationService.GetFeaturedAsync();
        var totalCount = await _recommendationService.GetTotalCountAsync(category);
        var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);

        var response = new RecommendationListResponseDto
        {
            Items = recommendations.Select(r => new RecommendationDto
            {
                Id = r.Id,
                Person = new PersonDto
                {
                    Id = r.Person?.Id ?? Guid.Empty,
                    Name = r.Person?.Name ?? string.Empty,
                    Role = r.Person?.Role ?? string.Empty,
                    Company = r.Person?.Company,
                    AvatarUrl = r.Person?.AvatarUrl,
                    LinkedInUrl = r.Person?.LinkedInUrl
                },
                Quote = r.Quote,
                Category = r.Category,
                IsFeatured = r.IsFeatured,
                CreatedAt = r.CreatedAt,
                OptionalUrl = r.OptionalUrl
            }),
            Counts = new RecommendationCountsDto
            {
                All = counts.All,
                Work = counts.Work,
                Projects = counts.Projects,
                Mentors = counts.Mentors
            },
            Featured = featured.Select(r => new RecommendationDto
            {
                Id = r.Id,
                Person = new PersonDto
                {
                    Id = r.Person?.Id ?? Guid.Empty,
                    Name = r.Person?.Name ?? string.Empty,
                    Role = r.Person?.Role ?? string.Empty,
                    Company = r.Person?.Company,
                    AvatarUrl = r.Person?.AvatarUrl,
                    LinkedInUrl = r.Person?.LinkedInUrl
                },
                Quote = r.Quote,
                Category = r.Category,
                IsFeatured = r.IsFeatured,
                CreatedAt = r.CreatedAt,
                OptionalUrl = r.OptionalUrl
            }),
            Pagination = new PaginationDto
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                HasNextPage = page < totalPages,
                HasPreviousPage = page > 1
            }
        };

        return Ok(response);
    }

    [HttpGet("featured")]
    public async Task<ActionResult<IEnumerable<RecommendationDto>>> GetFeatured()
    {
        var recommendations = await _recommendationService.GetFeaturedAsync();
        var dtos = recommendations.Select(r => new RecommendationDto
        {
            Id = r.Id,
            Person = new PersonDto
            {
                Id = r.Person?.Id ?? Guid.Empty,
                Name = r.Person?.Name ?? string.Empty,
                Role = r.Person?.Role ?? string.Empty,
                Company = r.Person?.Company,
                AvatarUrl = r.Person?.AvatarUrl,
                LinkedInUrl = r.Person?.LinkedInUrl
            },
            Quote = r.Quote,
            Category = r.Category,
            IsFeatured = r.IsFeatured,
            CreatedAt = r.CreatedAt,
            OptionalUrl = r.OptionalUrl
        });
        return Ok(dtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<RecommendationDto>> GetById(Guid id)
    {
        var recommendation = await _recommendationService.GetByIdAsync(id);
        if (recommendation == null) return NotFound();

        var dto = new RecommendationDto
        {
            Id = recommendation.Id,
            Person = new PersonDto
            {
                Id = recommendation.Person?.Id ?? Guid.Empty,
                Name = recommendation.Person?.Name ?? string.Empty,
                Role = recommendation.Person?.Role ?? string.Empty,
                Company = recommendation.Person?.Company,
                AvatarUrl = recommendation.Person?.AvatarUrl,
                LinkedInUrl = recommendation.Person?.LinkedInUrl
            },
            Quote = recommendation.Quote,
            Category = recommendation.Category,
            IsFeatured = recommendation.IsFeatured,
            CreatedAt = recommendation.CreatedAt,
            OptionalUrl = recommendation.OptionalUrl
        };
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<RecommendationDto>> Create([FromBody] RecommendationDto dto)
    {
        var recommendation = new Recommendation
        {
            PersonId = dto.Person.Id,
            Quote = dto.Quote,
            Category = dto.Category,
            IsFeatured = dto.IsFeatured,
            OptionalUrl = dto.OptionalUrl,
            Status = "approved" // Admin-created recommendations are auto-approved
        };

        var created = await _recommendationService.CreateAsync(recommendation);
        var createdDto = new RecommendationDto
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
            Quote = created.Quote,
            Category = created.Category,
            IsFeatured = created.IsFeatured,
            CreatedAt = created.CreatedAt,
            OptionalUrl = created.OptionalUrl
        };
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, createdDto);
    }

    [HttpPost("submit")]
    [Authorize]
    public async Task<ActionResult<UserRecommendationDto>> Submit([FromBody] RecommendationSubmissionDto dto)
    {
        // Get user ID from claims
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized("User ID not found in token");
        }

        // Validate required fields
        if (string.IsNullOrWhiteSpace(dto.Quote))
        {
            return BadRequest("Quote is required");
        }

        if (string.IsNullOrWhiteSpace(dto.Category))
        {
            return BadRequest("Category is required");
        }

        // Validate category
        var validCategories = new[] { "Work", "Projects", "Mentors" };
        if (!validCategories.Contains(dto.Category))
        {
            return BadRequest("Invalid category. Must be one of: Work, Projects, Mentors");
        }

        // For user submissions, we need to create a Person record for the user
        // In a real implementation, this would come from the user's profile
        // For now, we'll use a placeholder or fetch from auth-service
        var person = new Person
        {
            Name = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? "Anonymous",
            Role = "User",
            Company = null,
            AvatarUrl = null,
            LinkedInUrl = null
        };

        // Create person first
        var createdPerson = await _personService.CreateAsync(person);

        // Create recommendation with the actual person ID
        var recommendation = new Recommendation
        {
            PersonId = createdPerson.Id,
            Quote = dto.Quote,
            Category = dto.Category,
            OptionalUrl = dto.OptionalUrl,
            Status = "pending",
            SubmittedByUserId = userId
        };

        var created = await _recommendationService.SubmitAsync(recommendation, userId);

        var userRecommendation = new UserRecommendationDto
        {
            Id = created.Id,
            Person = new PersonDto
            {
                Id = createdPerson.Id,
                Name = createdPerson.Name,
                Role = createdPerson.Role,
                Company = createdPerson.Company,
                AvatarUrl = createdPerson.AvatarUrl,
                LinkedInUrl = createdPerson.LinkedInUrl
            },
            Quote = created.Quote,
            Category = created.Category,
            IsFeatured = created.IsFeatured,
            CreatedAt = created.CreatedAt,
            OptionalUrl = created.OptionalUrl,
            Status = created.Status,
            SubmittedByUserId = created.SubmittedByUserId,
            UpdatedAt = created.UpdatedAt
        };

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, userRecommendation);
    }

    [HttpGet("me/submissions")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<UserRecommendationDto>>> GetMySubmissions()
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized("User ID not found in token");
        }

        var recommendations = await _recommendationService.GetByUserIdAsync(userId);
        var dtos = recommendations.Select(r => new UserRecommendationDto
        {
            Id = r.Id,
            Person = new PersonDto
            {
                Id = r.Person?.Id ?? Guid.Empty,
                Name = r.Person?.Name ?? string.Empty,
                Role = r.Person?.Role ?? string.Empty,
                Company = r.Person?.Company,
                AvatarUrl = r.Person?.AvatarUrl,
                LinkedInUrl = r.Person?.LinkedInUrl
            },
            Quote = r.Quote,
            Category = r.Category,
            IsFeatured = r.IsFeatured,
            CreatedAt = r.CreatedAt,
            OptionalUrl = r.OptionalUrl,
            Status = r.Status,
            SubmittedByUserId = r.SubmittedByUserId,
            UpdatedAt = r.UpdatedAt
        });
        return Ok(dtos);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<RecommendationDto>> Update(Guid id, [FromBody] RecommendationDto dto)
    {
        var existing = await _recommendationService.GetByIdAsync(id);
        if (existing == null) return NotFound();

        existing.PersonId = dto.Person.Id;
        existing.Quote = dto.Quote;
        existing.Category = dto.Category;
        existing.IsFeatured = dto.IsFeatured;
        existing.OptionalUrl = dto.OptionalUrl;

        var updated = await _recommendationService.UpdateAsync(existing);
        var updatedDto = new RecommendationDto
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
            Quote = updated.Quote,
            Category = updated.Category,
            IsFeatured = updated.IsFeatured,
            CreatedAt = updated.CreatedAt,
            OptionalUrl = updated.OptionalUrl
        };
        return Ok(updatedDto);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _recommendationService.DeleteAsync(id);
        if (!result) return NotFound();
        return NoContent();
    }

    [HttpPost("{id}/approve")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<RecommendationDto>> Approve(Guid id)
    {
        var recommendation = await _recommendationService.ApproveAsync(id);
        var dto = new RecommendationDto
        {
            Id = recommendation.Id,
            Person = new PersonDto
            {
                Id = recommendation.Person?.Id ?? Guid.Empty,
                Name = recommendation.Person?.Name ?? string.Empty,
                Role = recommendation.Person?.Role ?? string.Empty,
                Company = recommendation.Person?.Company,
                AvatarUrl = recommendation.Person?.AvatarUrl,
                LinkedInUrl = recommendation.Person?.LinkedInUrl
            },
            Quote = recommendation.Quote,
            Category = recommendation.Category,
            IsFeatured = recommendation.IsFeatured,
            CreatedAt = recommendation.CreatedAt,
            OptionalUrl = recommendation.OptionalUrl
        };
        return Ok(dto);
    }

    [HttpPost("{id}/reject")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<RecommendationDto>> Reject(Guid id)
    {
        var recommendation = await _recommendationService.RejectAsync(id);
        var dto = new RecommendationDto
        {
            Id = recommendation.Id,
            Person = new PersonDto
            {
                Id = recommendation.Person?.Id ?? Guid.Empty,
                Name = recommendation.Person?.Name ?? string.Empty,
                Role = recommendation.Person?.Role ?? string.Empty,
                Company = recommendation.Person?.Company,
                AvatarUrl = recommendation.Person?.AvatarUrl,
                LinkedInUrl = recommendation.Person?.LinkedInUrl
            },
            Quote = recommendation.Quote,
            Category = recommendation.Category,
            IsFeatured = recommendation.IsFeatured,
            CreatedAt = recommendation.CreatedAt,
            OptionalUrl = recommendation.OptionalUrl
        };
        return Ok(dto);
    }
}
