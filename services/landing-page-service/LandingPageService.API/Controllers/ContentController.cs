// filepath: LandingPageService.API/Controllers/ContentController.cs
// layer:    API / Controllers
// purpose:  Content management endpoints for landing page sections with real database persistence

using System.Text.Json;
using LandingPageService.API.DTOs;
using LandingPageService.Application.Interfaces.Messaging;
using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Persistence;
using LandingPageService.Infrastructure.Repositories;
using LandingPageService.Infrastructure.Resilience;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LandingPageService.API.Controllers;

/// <summary>
/// Content management endpoints for landing page sections.
/// GET endpoints are public, PUT endpoints require Admin JWT.
/// </summary>
[ApiController]
[Route("api/v1/content")]
[Produces("application/json")]
public sealed class ContentController : ControllerBase
{
    private readonly IContentRepository _contentRepository;
    private readonly ILogger<ContentController> _logger;
    private readonly IOutboxEmitter _outboxEmitter;
    private readonly AppDbContext _dbContext;

    /// <summary>Creates the content controller.</summary>
    /// <param name="contentRepository">The content repository.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="outboxEmitter">The outbox emitter for staging events.</param>
    /// <param name="dbContext">The database context.</param>
    public ContentController(
        IContentRepository contentRepository,
        ILogger<ContentController> logger,
        IOutboxEmitter outboxEmitter,
        AppDbContext dbContext)
    {
        _contentRepository = contentRepository;
        _logger = logger;
        _outboxEmitter = outboxEmitter;
        _dbContext = dbContext;
    }

    // Intro Content
    [HttpGet("intro")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetIntro(CancellationToken ct)
    {
        var section = await _contentRepository.GetByTypeAsync("intro", ct);
        if (section == null)
        {
            return NotFound(new { error = "Intro content not found" });
        }

        var content = JsonSerializer.Deserialize<IntroContentDto>(section.Content);
        return Ok(new ContentSectionDto
        {
            Id = section.Id,
            SectionType = section.SectionType,
            Content = content ?? new IntroContentDto(),
            IsPublished = section.IsPublished,
            DisplayOrder = section.DisplayOrder,
            Version = section.Version,
            CreatedAt = section.CreatedAt,
            UpdatedAt = section.UpdatedAt
        });
    }

    [HttpPut("intro")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateIntro([FromBody] IntroContentDto content, CancellationToken ct)
    {
        if (content == null)
        {
            return BadRequest(new { error = "Content cannot be null" });
        }

        var userId = GetUserId() ?? Guid.Empty;
        var userType = User.FindFirst("userType")?.Value ?? "admin";
        var existing = await _contentRepository.GetByTypeAsync("intro", ct);
        var sectionContent = JsonSerializer.Serialize(content);
        var isNew = existing == null;

        await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            if (isNew)
            {
                var newSection = new ContentSection
                {
                    SectionType = "intro",
                    Content = sectionContent,
                    IsPublished = true,
                    DisplayOrder = 0,
                    UpdatedBy = userId
                };
                await _contentRepository.CreateAsync(newSection, ct);
                _logger.LogInformation("Intro content created by admin {UserId}", User.Identity?.Name);
            }
            else
            {
                existing.Content = sectionContent;
                existing.UpdatedBy = userId;
                await _contentRepository.UpdateAsync(existing, ct);
                _logger.LogInformation("Intro content updated by admin {UserId}", User.Identity?.Name);
            }

            // Emit event for notification-service
            var payload = new
            {
                sectionType = "intro",
                action = isNew ? "created" : "updated",
                updatedBy = userId,
                timestamp = DateTime.UtcNow
            };

            await _outboxEmitter.EmitAsync(
                userId: userId,
                userType: userType,
                eventType: "content.updated",
                routingKey: "content.updated",
                payload: payload,
                priority: "normal",
                ct: ct);

            await _dbContext.SaveChangesAsync(ct);
        });

        return Ok(new { message = "Intro content updated successfully", timestamp = DateTime.UtcNow });
    }

    // Identity Content
    [HttpGet("identity")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetIdentity(CancellationToken ct)
    {
        var section = await _contentRepository.GetByTypeAsync("identity", ct);
        if (section == null)
        {
            return NotFound(new { error = "Identity content not found" });
        }

        var content = JsonSerializer.Deserialize<IdentityContentDto>(section.Content);
        return Ok(new ContentSectionDto
        {
            Id = section.Id,
            SectionType = section.SectionType,
            Content = content ?? new IdentityContentDto(),
            IsPublished = section.IsPublished,
            DisplayOrder = section.DisplayOrder,
            Version = section.Version,
            CreatedAt = section.CreatedAt,
            UpdatedAt = section.UpdatedAt
        });
    }

    [HttpPut("identity")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateIdentity([FromBody] IdentityContentDto content, CancellationToken ct)
    {
        if (content == null)
        {
            return BadRequest(new { error = "Content cannot be null" });
        }

        var userId = GetUserId() ?? Guid.Empty;
        var userType = User.FindFirst("userType")?.Value ?? "admin";
        var existing = await _contentRepository.GetByTypeAsync("identity", ct);
        var sectionContent = JsonSerializer.Serialize(content);
        var isNew = existing == null;

        await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            if (isNew)
            {
                var newSection = new ContentSection
                {
                    SectionType = "identity",
                    Content = sectionContent,
                    IsPublished = true,
                    DisplayOrder = 0,
                    UpdatedBy = userId
                };
                await _contentRepository.CreateAsync(newSection, ct);
                _logger.LogInformation("Identity content created by admin {UserId}", User.Identity?.Name);
            }
            else
            {
                existing.Content = sectionContent;
                existing.UpdatedBy = userId;
                await _contentRepository.UpdateAsync(existing, ct);
                _logger.LogInformation("Identity content updated by admin {UserId}", User.Identity?.Name);
            }

            var payload = new
            {
                sectionType = "identity",
                action = isNew ? "created" : "updated",
                updatedBy = userId,
                timestamp = DateTime.UtcNow
            };

            await _outboxEmitter.EmitAsync(
                userId: userId,
                userType: userType,
                eventType: "content.updated",
                routingKey: "content.updated",
                payload: payload,
                priority: "normal",
                ct: ct);

            await _dbContext.SaveChangesAsync(ct);
        });

        return Ok(new { message = "Identity content updated successfully", timestamp = DateTime.UtcNow });
    }

    // Story Content
    [HttpGet("story")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStory(CancellationToken ct)
    {
        var section = await _contentRepository.GetByTypeAsync("story", ct);
        if (section == null)
        {
            return NotFound(new { error = "Story content not found" });
        }

        var content = JsonSerializer.Deserialize<StoryContentDto>(section.Content);
        return Ok(new ContentSectionDto
        {
            Id = section.Id,
            SectionType = section.SectionType,
            Content = content ?? new StoryContentDto(),
            IsPublished = section.IsPublished,
            DisplayOrder = section.DisplayOrder,
            Version = section.Version,
            CreatedAt = section.CreatedAt,
            UpdatedAt = section.UpdatedAt
        });
    }

    [HttpPut("story")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateStory([FromBody] StoryContentDto content, CancellationToken ct)
    {
        if (content == null)
        {
            return BadRequest(new { error = "Content cannot be null" });
        }

        var userId = GetUserId() ?? Guid.Empty;
        var userType = User.FindFirst("userType")?.Value ?? "admin";
        var existing = await _contentRepository.GetByTypeAsync("story", ct);
        var sectionContent = JsonSerializer.Serialize(content);
        var isNew = existing == null;

        await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            if (isNew)
            {
                var newSection = new ContentSection
                {
                    SectionType = "story",
                    Content = sectionContent,
                    IsPublished = true,
                    DisplayOrder = 0,
                    UpdatedBy = userId
                };
                await _contentRepository.CreateAsync(newSection, ct);
                _logger.LogInformation("Story content created by admin {UserId}", User.Identity?.Name);
            }
            else
            {
                existing.Content = sectionContent;
                existing.UpdatedBy = userId;
                await _contentRepository.UpdateAsync(existing, ct);
                _logger.LogInformation("Story content updated by admin {UserId}", User.Identity?.Name);
            }

            var payload = new
            {
                sectionType = "story",
                action = isNew ? "created" : "updated",
                updatedBy = userId,
                timestamp = DateTime.UtcNow
            };

            await _outboxEmitter.EmitAsync(
                userId: userId,
                userType: userType,
                eventType: "content.updated",
                routingKey: "content.updated",
                payload: payload,
                priority: "normal",
                ct: ct);

            await _dbContext.SaveChangesAsync(ct);
        });

        return Ok(new { message = "Story content updated successfully", timestamp = DateTime.UtcNow });
    }

    // Values Content
    [HttpGet("values")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetValues(CancellationToken ct)
    {
        var section = await _contentRepository.GetByTypeAsync("values", ct);
        if (section == null)
        {
            return NotFound(new { error = "Values content not found" });
        }

        var content = JsonSerializer.Deserialize<ValuesContentDto>(section.Content);
        return Ok(new ContentSectionDto
        {
            Id = section.Id,
            SectionType = section.SectionType,
            Content = content ?? new ValuesContentDto(),
            IsPublished = section.IsPublished,
            DisplayOrder = section.DisplayOrder,
            Version = section.Version,
            CreatedAt = section.CreatedAt,
            UpdatedAt = section.UpdatedAt
        });
    }

    [HttpPut("values")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateValues([FromBody] ValuesContentDto content, CancellationToken ct)
    {
        if (content == null)
        {
            return BadRequest(new { error = "Content cannot be null" });
        }

        var userId = GetUserId() ?? Guid.Empty;
        var userType = User.FindFirst("userType")?.Value ?? "admin";
        var existing = await _contentRepository.GetByTypeAsync("values", ct);
        var sectionContent = JsonSerializer.Serialize(content);
        var isNew = existing == null;

        await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            if (isNew)
            {
                var newSection = new ContentSection
                {
                    SectionType = "values",
                    Content = sectionContent,
                    IsPublished = true,
                    DisplayOrder = 0,
                    UpdatedBy = userId
                };
                await _contentRepository.CreateAsync(newSection, ct);
                _logger.LogInformation("Values content created by admin {UserId}", User.Identity?.Name);
            }
            else
            {
                existing.Content = sectionContent;
                existing.UpdatedBy = userId;
                await _contentRepository.UpdateAsync(existing, ct);
                _logger.LogInformation("Values content updated by admin {UserId}", User.Identity?.Name);
            }

            var payload = new
            {
                sectionType = "values",
                action = isNew ? "created" : "updated",
                updatedBy = userId,
                timestamp = DateTime.UtcNow
            };

            await _outboxEmitter.EmitAsync(
                userId: userId,
                userType: userType,
                eventType: "content.updated",
                routingKey: "content.updated",
                payload: payload,
                priority: "normal",
                ct: ct);

            await _dbContext.SaveChangesAsync(ct);
        });

        return Ok(new { message = "Values content updated successfully", timestamp = DateTime.UtcNow });
    }

    // Interest Content
    [HttpGet("interest")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetInterest(CancellationToken ct)
    {
        var section = await _contentRepository.GetByTypeAsync("interest", ct);
        if (section == null)
        {
            return NotFound(new { error = "Interest content not found" });
        }

        var content = JsonSerializer.Deserialize<InterestContentDto>(section.Content);
        return Ok(new ContentSectionDto
        {
            Id = section.Id,
            SectionType = section.SectionType,
            Content = content ?? new InterestContentDto(),
            IsPublished = section.IsPublished,
            DisplayOrder = section.DisplayOrder,
            Version = section.Version,
            CreatedAt = section.CreatedAt,
            UpdatedAt = section.UpdatedAt
        });
    }

    [HttpPut("interest")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateInterest([FromBody] InterestContentDto content, CancellationToken ct)
    {
        if (content == null)
        {
            return BadRequest(new { error = "Content cannot be null" });
        }

        var userId = GetUserId() ?? Guid.Empty;
        var userType = User.FindFirst("userType")?.Value ?? "admin";
        var existing = await _contentRepository.GetByTypeAsync("interest", ct);
        var sectionContent = JsonSerializer.Serialize(content);
        var isNew = existing == null;

        await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            if (isNew)
            {
                var newSection = new ContentSection
                {
                    SectionType = "interest",
                    Content = sectionContent,
                    IsPublished = true,
                    DisplayOrder = 0,
                    UpdatedBy = userId
                };
                await _contentRepository.CreateAsync(newSection, ct);
                _logger.LogInformation("Interest content created by admin {UserId}", User.Identity?.Name);
            }
            else
            {
                existing.Content = sectionContent;
                existing.UpdatedBy = userId;
                await _contentRepository.UpdateAsync(existing, ct);
                _logger.LogInformation("Interest content updated by admin {UserId}", User.Identity?.Name);
            }

            var payload = new
            {
                sectionType = "interest",
                action = isNew ? "created" : "updated",
                updatedBy = userId,
                timestamp = DateTime.UtcNow
            };

            await _outboxEmitter.EmitAsync(
                userId: userId,
                userType: userType,
                eventType: "content.updated",
                routingKey: "content.updated",
                payload: payload,
                priority: "normal",
                ct: ct);

            await _dbContext.SaveChangesAsync(ct);
        });

        return Ok(new { message = "Interest content updated successfully", timestamp = DateTime.UtcNow });
    }

    // Passion Content
    [HttpGet("passion")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPassion(CancellationToken ct)
    {
        var section = await _contentRepository.GetByTypeAsync("passion", ct);
        if (section == null)
        {
            return NotFound(new { error = "Passion content not found" });
        }

        var content = JsonSerializer.Deserialize<PassionContentDto>(section.Content);
        return Ok(new ContentSectionDto
        {
            Id = section.Id,
            SectionType = section.SectionType,
            Content = content ?? new PassionContentDto(),
            IsPublished = section.IsPublished,
            DisplayOrder = section.DisplayOrder,
            Version = section.Version,
            CreatedAt = section.CreatedAt,
            UpdatedAt = section.UpdatedAt
        });
    }

    [HttpPut("passion")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdatePassion([FromBody] PassionContentDto content, CancellationToken ct)
    {
        if (content == null)
        {
            return BadRequest(new { error = "Content cannot be null" });
        }

        var userId = GetUserId() ?? Guid.Empty;
        var userType = User.FindFirst("userType")?.Value ?? "admin";
        var existing = await _contentRepository.GetByTypeAsync("passion", ct);
        var sectionContent = JsonSerializer.Serialize(content);
        var isNew = existing == null;

        await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            if (isNew)
            {
                var newSection = new ContentSection
                {
                    SectionType = "passion",
                    Content = sectionContent,
                    IsPublished = true,
                    DisplayOrder = 0,
                    UpdatedBy = userId
                };
                await _contentRepository.CreateAsync(newSection, ct);
                _logger.LogInformation("Passion content created by admin {UserId}", User.Identity?.Name);
            }
            else
            {
                existing.Content = sectionContent;
                existing.UpdatedBy = userId;
                await _contentRepository.UpdateAsync(existing, ct);
                _logger.LogInformation("Passion content updated by admin {UserId}", User.Identity?.Name);
            }

            var payload = new
            {
                sectionType = "passion",
                action = isNew ? "created" : "updated",
                updatedBy = userId,
                timestamp = DateTime.UtcNow
            };

            await _outboxEmitter.EmitAsync(
                userId: userId,
                userType: userType,
                eventType: "content.updated",
                routingKey: "content.updated",
                payload: payload,
                priority: "normal",
                ct: ct);

            await _dbContext.SaveChangesAsync(ct);
        });

        return Ok(new { message = "Passion content updated successfully", timestamp = DateTime.UtcNow });
    }

    // Hobbies Content
    [HttpGet("hobbies")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetHobbies(CancellationToken ct)
    {
        var section = await _contentRepository.GetByTypeAsync("hobbies", ct);
        if (section == null)
        {
            return NotFound(new { error = "Hobbies content not found" });
        }

        var content = JsonSerializer.Deserialize<HobbiesContentDto>(section.Content);
        return Ok(new ContentSectionDto
        {
            Id = section.Id,
            SectionType = section.SectionType,
            Content = content ?? new HobbiesContentDto(),
            IsPublished = section.IsPublished,
            DisplayOrder = section.DisplayOrder,
            Version = section.Version,
            CreatedAt = section.CreatedAt,
            UpdatedAt = section.UpdatedAt
        });
    }

    [HttpPut("hobbies")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateHobbies([FromBody] HobbiesContentDto content, CancellationToken ct)
    {
        if (content == null)
        {
            return BadRequest(new { error = "Content cannot be null" });
        }

        var userId = GetUserId() ?? Guid.Empty;
        var userType = User.FindFirst("userType")?.Value ?? "admin";
        var existing = await _contentRepository.GetByTypeAsync("hobbies", ct);
        var sectionContent = JsonSerializer.Serialize(content);
        var isNew = existing == null;

        await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            if (isNew)
            {
                var newSection = new ContentSection
                {
                    SectionType = "hobbies",
                    Content = sectionContent,
                    IsPublished = true,
                    DisplayOrder = 0,
                    UpdatedBy = userId
                };
                await _contentRepository.CreateAsync(newSection, ct);
                _logger.LogInformation("Hobbies content created by admin {UserId}", User.Identity?.Name);
            }
            else
            {
                existing.Content = sectionContent;
                existing.UpdatedBy = userId;
                await _contentRepository.UpdateAsync(existing, ct);
                _logger.LogInformation("Hobbies content updated by admin {UserId}", User.Identity?.Name);
            }

            var payload = new
            {
                sectionType = "hobbies",
                action = isNew ? "created" : "updated",
                updatedBy = userId,
                timestamp = DateTime.UtcNow
            };

            await _outboxEmitter.EmitAsync(
                userId: userId,
                userType: userType,
                eventType: "content.updated",
                routingKey: "content.updated",
                payload: payload,
                priority: "normal",
                ct: ct);

            await _dbContext.SaveChangesAsync(ct);
        });

        return Ok(new { message = "Hobbies content updated successfully", timestamp = DateTime.UtcNow });
    }

    // Beyond Code Content
    [HttpGet("beyond-code")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBeyondCode(CancellationToken ct)
    {
        var section = await _contentRepository.GetByTypeAsync("beyond-code", ct);
        if (section == null)
        {
            return NotFound(new { error = "Beyond code content not found" });
        }

        var content = JsonSerializer.Deserialize<BeyondCodeContentDto>(section.Content);
        return Ok(new ContentSectionDto
        {
            Id = section.Id,
            SectionType = section.SectionType,
            Content = content ?? new BeyondCodeContentDto(),
            IsPublished = section.IsPublished,
            DisplayOrder = section.DisplayOrder,
            Version = section.Version,
            CreatedAt = section.CreatedAt,
            UpdatedAt = section.UpdatedAt
        });
    }

    [HttpPut("beyond-code")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateBeyondCode([FromBody] BeyondCodeContentDto content, CancellationToken ct)
    {
        if (content == null)
        {
            return BadRequest(new { error = "Content cannot be null" });
        }

        var userId = GetUserId() ?? Guid.Empty;
        var userType = User.FindFirst("userType")?.Value ?? "admin";
        var existing = await _contentRepository.GetByTypeAsync("beyond-code", ct);
        var sectionContent = JsonSerializer.Serialize(content);
        var isNew = existing == null;

        await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            if (isNew)
            {
                var newSection = new ContentSection
                {
                    SectionType = "beyond-code",
                    Content = sectionContent,
                    IsPublished = true,
                    DisplayOrder = 0,
                    UpdatedBy = userId
                };
                await _contentRepository.CreateAsync(newSection, ct);
                _logger.LogInformation("Beyond code content created by admin {UserId}", User.Identity?.Name);
            }
            else
            {
                existing.Content = sectionContent;
                existing.UpdatedBy = userId;
                await _contentRepository.UpdateAsync(existing, ct);
                _logger.LogInformation("Beyond code content updated by admin {UserId}", User.Identity?.Name);
            }

            var payload = new
            {
                sectionType = "beyond-code",
                action = isNew ? "created" : "updated",
                updatedBy = userId,
                timestamp = DateTime.UtcNow
            };

            await _outboxEmitter.EmitAsync(
                userId: userId,
                userType: userType,
                eventType: "content.updated",
                routingKey: "content.updated",
                payload: payload,
                priority: "normal",
                ct: ct);

            await _dbContext.SaveChangesAsync(ct);
        });

        return Ok(new { message = "Beyond code content updated successfully", timestamp = DateTime.UtcNow });
    }

    // Quote Content
    [HttpGet("quote")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetQuote(CancellationToken ct)
    {
        var section = await _contentRepository.GetByTypeAsync("quote", ct);
        if (section == null)
        {
            return NotFound(new { error = "Quote content not found" });
        }

        var content = JsonSerializer.Deserialize<QuoteContentDto>(section.Content);
        return Ok(new ContentSectionDto
        {
            Id = section.Id,
            SectionType = section.SectionType,
            Content = content ?? new QuoteContentDto(),
            IsPublished = section.IsPublished,
            DisplayOrder = section.DisplayOrder,
            Version = section.Version,
            CreatedAt = section.CreatedAt,
            UpdatedAt = section.UpdatedAt
        });
    }

    [HttpPut("quote")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateQuote([FromBody] QuoteContentDto content, CancellationToken ct)
    {
        if (content == null)
        {
            return BadRequest(new { error = "Content cannot be null" });
        }

        var userId = GetUserId() ?? Guid.Empty;
        var userType = User.FindFirst("userType")?.Value ?? "admin";
        var existing = await _contentRepository.GetByTypeAsync("quote", ct);
        var sectionContent = JsonSerializer.Serialize(content);
        var isNew = existing == null;

        await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            if (isNew)
            {
                var newSection = new ContentSection
                {
                    SectionType = "quote",
                    Content = sectionContent,
                    IsPublished = true,
                    DisplayOrder = 0,
                    UpdatedBy = userId
                };
                await _contentRepository.CreateAsync(newSection, ct);
                _logger.LogInformation("Quote content created by admin {UserId}", User.Identity?.Name);
            }
            else
            {
                existing.Content = sectionContent;
                existing.UpdatedBy = userId;
                await _contentRepository.UpdateAsync(existing, ct);
                _logger.LogInformation("Quote content updated by admin {UserId}", User.Identity?.Name);
            }

            var payload = new
            {
                sectionType = "quote",
                action = isNew ? "created" : "updated",
                updatedBy = userId,
                timestamp = DateTime.UtcNow
            };

            await _outboxEmitter.EmitAsync(
                userId: userId,
                userType: userType,
                eventType: "content.updated",
                routingKey: "content.updated",
                payload: payload,
                priority: "normal",
                ct: ct);

            await _dbContext.SaveChangesAsync(ct);
        });

        return Ok(new { message = "Quote content updated successfully", timestamp = DateTime.UtcNow });
    }

    /// <summary>
    /// GET /api/v1/content - returns all published content sections.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllContent(CancellationToken ct)
    {
        var sections = await _contentRepository.GetPublishedAsync(ct);
        var result = sections.Select(s => new ContentSectionDto
        {
            Id = s.Id,
            SectionType = s.SectionType,
            Content = JsonSerializer.Deserialize<object>(s.Content) ?? new(),
            IsPublished = s.IsPublished,
            DisplayOrder = s.DisplayOrder,
            Version = s.Version,
            CreatedAt = s.CreatedAt,
            UpdatedAt = s.UpdatedAt
        });

        return Ok(result);
    }

    private Guid? GetUserId()
    {
        // Try multiple claim types that might contain the user ID
        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                       ?? User.FindFirst("sub")?.Value
                       ?? User.FindFirst("userId")?.Value
                       ?? User.FindFirst("nameid")?.Value;
        
        if (Guid.TryParse(userIdClaim, out var userId))
        {
            return userId;
        }
        return null;
    }
}
