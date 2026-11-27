// filepath: LandingPageService.API/Controllers/AdminController.cs
// layer:    API / Controllers
// purpose:  Admin endpoints for content management and system administration with real data

using LandingPageService.Application.Interfaces.Messaging;
using LandingPageService.Infrastructure.Persistence;
using LandingPageService.Infrastructure.Repositories;
using LandingPageService.Infrastructure.Resilience;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LandingPageService.API.Controllers;

/// <summary>
/// Admin endpoints for managing landing page content and system administration.
/// All endpoints require JWT authentication with Admin role.
/// </summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Policy = "Admin")]
[Produces("application/json")]
public sealed class AdminController : ControllerBase
{
    private readonly ILogger<AdminController> _logger;
    private readonly IOutboxEmitter _outboxEmitter;
    private readonly AppDbContext _dbContext;
    private readonly IContentRepository _contentRepository;
    private readonly IMediaRepository _mediaRepository;
    private readonly IConfigRepository _configRepository;
    private readonly IAnalyticsRepository _analyticsRepository;

    /// <summary>Creates the admin controller.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="outboxEmitter">The outbox emitter for staging events.</param>
    /// <param name="dbContext">The database context.</param>
    /// <param name="contentRepository">The content repository.</param>
    /// <param name="mediaRepository">The media repository.</param>
    /// <param name="configRepository">The config repository.</param>
    /// <param name="analyticsRepository">The analytics repository.</param>
    public AdminController(
        ILogger<AdminController> logger,
        IOutboxEmitter outboxEmitter,
        AppDbContext dbContext,
        IContentRepository contentRepository,
        IMediaRepository mediaRepository,
        IConfigRepository configRepository,
        IAnalyticsRepository analyticsRepository)
    {
        _logger = logger;
        _outboxEmitter = outboxEmitter;
        _dbContext = dbContext;
        _contentRepository = contentRepository;
        _mediaRepository = mediaRepository;
        _configRepository = configRepository;
        _analyticsRepository = analyticsRepository;
    }

    /// <summary>
    /// GET /api/v1/admin/status - returns admin system status.
    /// </summary>
    [HttpGet("status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult GetStatus()
    {
        _logger.LogInformation("Admin status check by user {UserId}", User.Identity?.Name);
        
        return Ok(new
        {
            status = "operational",
            service = "LandingPageService",
            timestamp = DateTime.UtcNow,
            adminUser = User.Identity?.Name
        });
    }

    /// <summary>
    /// GET /api/v1/admin/content - returns content management overview.
    /// </summary>
    [HttpGet("content")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetContentOverview(CancellationToken ct)
    {
        _logger.LogInformation("Admin content overview requested by user {UserId}", User.Identity?.Name);
        
        var contentSections = await _contentRepository.GetAllAsync(ct);
        var mediaAssets = await _mediaRepository.GetAllAsync(ct);
        
        return Ok(new
        {
            contentSections = contentSections.Select(s => new
            {
                s.Id,
                s.SectionType,
                s.IsPublished,
                s.DisplayOrder,
                s.Version,
                s.CreatedAt,
                s.UpdatedAt
            }),
            mediaAssets = mediaAssets.Select(m => new
            {
                m.Id,
                m.FileName,
                m.ContentType,
                m.FileSize,
                m.Category,
                m.IsActive,
                m.CreatedAt
            }),
            summary = new
            {
                totalContentSections = contentSections.Count(),
                publishedContentSections = contentSections.Count(s => s.IsPublished),
                totalMediaAssets = mediaAssets.Count(),
                activeMediaAssets = mediaAssets.Count(m => m.IsActive)
            },
            timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// POST /api/v1/admin/content - creates or updates content.
    /// </summary>
    [HttpPost("content")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ManageContent([FromBody] object content, CancellationToken ct)
    {
        _logger.LogInformation("Admin content management by user {UserId}", User.Identity?.Name);
        
        // This endpoint is for bulk content operations
        // For now, return a message indicating the endpoint is available
        return Ok(new
        {
            message = "Content management endpoint - use specific content endpoints for CRUD operations",
            timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// DELETE /api/v1/admin/content/{id} - deletes content by ID.
    /// </summary>
    [HttpDelete("content/{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeleteContent(Guid id, CancellationToken ct)
    {
        _logger.LogInformation("Admin content deletion by user {UserId} for content {ContentId}", User.Identity?.Name, id);
        
        var deleted = await _contentRepository.DeleteAsync(id, ct);
        if (!deleted)
        {
            return NotFound(new { error = "Content section not found" });
        }
        
        return Ok(new
        {
            message = $"Content section {id} deleted successfully",
            timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// GET /api/v1/admin/users - returns user management overview.
    /// </summary>
    [HttpGet("users")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetUsersOverview(CancellationToken ct)
    {
        _logger.LogInformation("Admin users overview requested by user {UserId}", User.Identity?.Name);
        
        // Get analytics data for user overview
        var eventCountByType = await _analyticsRepository.GetEventCountByTypeAsync(30, ct);
        var uniqueVisitors = await _analyticsRepository.GetUniqueVisitorCountAsync(30, ct);
        
        return Ok(new
        {
            message = "User management endpoint - analytics data available",
            analytics = new
            {
                uniqueVisitors = uniqueVisitors,
                eventCountByType = eventCountByType,
                periodDays = 30
            },
            timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// GET /api/v1/admin/system/health - returns detailed system health for admins.
    /// </summary>
    [HttpGet("system/health")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetSystemHealth(CancellationToken ct)
    {
        _logger.LogInformation("Admin system health check by user {UserId}", User.Identity?.Name);
        
        // Check database connectivity
        var dbHealthy = await _dbContext.Database.CanConnectAsync(ct);
        
        // Get counts for health metrics
        var contentCount = await _contentRepository.GetAllAsync(ct);
        var mediaCount = await _mediaRepository.GetAllAsync(ct);
        var configCount = await _configRepository.GetAllAsync(ct);
        
        return Ok(new
        {
            status = dbHealthy ? "healthy" : "degraded",
            service = "LandingPageService",
            version = "1.0.0",
            timestamp = DateTime.UtcNow,
            adminUser = User.Identity?.Name,
            environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production",
            database = new
            {
                connected = dbHealthy,
                contentSections = contentCount.Count(),
                mediaAssets = mediaCount.Count(),
                siteConfigs = configCount.Count()
            }
        });
    }

    /// <summary>
    /// POST /api/v1/admin/test/emit-notification - emits a test notification event to the outbox.
    /// This is for testing the notification flow end-to-end.
    /// </summary>
    [HttpPost("test/emit-notification")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> EmitTestNotification([FromBody] EmitNotificationRequest? request, CancellationToken ct)
    {
        try
        {
            var userId = request?.UserId ?? Guid.NewGuid();
            var userType = request?.UserType ?? "admin";
            var eventType = request?.EventType ?? "landing.test.notification";
            var message = request?.Message ?? "Test notification from landing-page-service";

            _logger.LogInformation("Emitting test notification event {EventType} for user {UserId}", eventType, userId);

            var payload = new
            {
                message = message,
                testId = Guid.NewGuid().ToString(),
                emittedAt = DateTime.UtcNow,
                source = "landing-page-service-test"
            };

            await _dbContext.Database.ExecuteInResilientTransactionAsync(async () =>
            {
                await _outboxEmitter.EmitAsync(
                    userId: userId,
                    userType: userType,
                    eventType: eventType,
                    routingKey: eventType,
                    payload: payload,
                    priority: "normal",
                    ct: ct);

                await _dbContext.SaveChangesAsync(ct);
            });

            _logger.LogInformation("Test notification event {EventType} emitted successfully", eventType);

            return Ok(new
            {
                message = "Test notification event emitted successfully",
                eventType = eventType,
                userId = userId,
                userType = userType,
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to emit test notification event");
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                error = "Failed to emit notification event",
                message = ex.Message
            });
        }
    }
}

/// <summary>
/// Request DTO for emitting test notifications.
/// </summary>
public sealed class EmitNotificationRequest
{
    /// <summary>The user ID to send the notification to.</summary>
    public Guid? UserId { get; set; }

    /// <summary>The user type (admin, user, system).</summary>
    public string? UserType { get; set; }

    /// <summary>The event type for the notification.</summary>
    public string? EventType { get; set; }

    /// <summary>The notification message.</summary>
    public string? Message { get; set; }
}
