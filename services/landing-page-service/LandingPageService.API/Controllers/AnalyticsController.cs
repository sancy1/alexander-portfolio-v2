// filepath: LandingPageService.API/Controllers/AnalyticsController.cs
// layer:    API / Controllers
// purpose:  Analytics endpoints for page views and content views with real data

using LandingPageService.API.DTOs;
using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LandingPageService.API.Controllers;

/// <summary>
/// Analytics endpoints for tracking page views and content engagement.
/// All endpoints are public (no authentication required).
/// </summary>
[ApiController]
[Route("api/v1/analytics")]
[Produces("application/json")]
public sealed class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsRepository _analyticsRepository;
    private readonly ILogger<AnalyticsController> _logger;

    /// <summary>Creates the analytics controller.</summary>
    /// <param name="analyticsRepository">The analytics repository.</param>
    /// <param name="logger">The logger.</param>
    public AnalyticsController(IAnalyticsRepository analyticsRepository, ILogger<AnalyticsController> logger)
    {
        _analyticsRepository = analyticsRepository;
        _logger = logger;
    }

    /// <summary>
    /// GET /api/v1/analytics/page-views - returns page view analytics (Admin only).
    /// </summary>
    /// <param name="days">Number of days to look back (default: 30, max: 365).</param>
    [HttpGet("page-views")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetPageViews([FromQuery] int days = 30, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 365);
        _logger.LogInformation("Page views analytics requested for {Days} days", days);
        
        var pageStats = await _analyticsRepository.GetPageViewStatsAsync(days, ct);
        var uniqueVisitors = await _analyticsRepository.GetUniqueVisitorCountAsync(days, ct);
        var eventCountByType = await _analyticsRepository.GetEventCountByTypeAsync(days, ct);
        
        var totalPageViews = eventCountByType.GetValueOrDefault("page_view", 0);
        
        var topPages = pageStats.Select(p => new PageViewDto
        {
            PagePath = p.PagePath ?? "/",
            ViewCount = p.ViewCount,
            UniqueVisitors = p.UniqueVisitors
        }).ToList();

        return Ok(new AnalyticsSummaryDto
        {
            TotalPageViews = totalPageViews,
            UniqueVisitors = uniqueVisitors,
            TotalContentViews = eventCountByType.GetValueOrDefault("content_view", 0),
            AverageSessionDuration = 0, // Would need session tracking to calculate
            TopPages = topPages,
            TopContent = new List<ContentViewDto>(),
            PeriodDays = days
        });
    }

    /// <summary>
    /// GET /api/v1/analytics/content-views - returns content view analytics (Admin only).
    /// </summary>
    /// <param name="days">Number of days to look back (default: 30, max: 365).</param>
    [HttpGet("content-views")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetContentViews([FromQuery] int days = 30, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 365);
        _logger.LogInformation("Content views analytics requested for {Days} days", days);
        
        var contentStats = await _analyticsRepository.GetContentViewStatsAsync(days, ct);
        var uniqueVisitors = await _analyticsRepository.GetUniqueVisitorCountAsync(days, ct);
        var eventCountByType = await _analyticsRepository.GetEventCountByTypeAsync(days, ct);
        
        var totalContentViews = eventCountByType.GetValueOrDefault("content_view", 0);
        
        var topContent = contentStats.Select(c => new ContentViewDto
        {
            ContentSection = c.ContentSection ?? "unknown",
            ViewCount = c.ViewCount,
            UniqueVisitors = c.UniqueVisitors
        }).ToList();

        return Ok(new AnalyticsSummaryDto
        {
            TotalPageViews = eventCountByType.GetValueOrDefault("page_view", 0),
            UniqueVisitors = uniqueVisitors,
            TotalContentViews = totalContentViews,
            AverageSessionDuration = 0,
            TopPages = new List<PageViewDto>(),
            TopContent = topContent,
            PeriodDays = days
        });
    }

    /// <summary>
    /// POST /api/v1/analytics/track - tracks an analytics event.
    /// </summary>
    [HttpPost("track")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> TrackEvent([FromBody] TrackEventRequest request, CancellationToken ct)
    {
        if (request == null || string.IsNullOrEmpty(request.EventType))
        {
            return BadRequest(new { error = "Event type is required" });
        }

        var analyticsEvent = new AnalyticsEvent
        {
            EventType = request.EventType,
            PagePath = request.PagePath,
            ContentSection = request.ContentSection,
            SessionId = request.SessionId,
            UserId = GetUserId(),
            UserType = GetUserType(),
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent = Request.Headers.UserAgent.ToString(),
            Referrer = Request.Headers.Referer.ToString(),
            Metadata = request.Metadata != null ? System.Text.Json.JsonSerializer.Serialize(request.Metadata) : null,
            EventTime = DateTime.UtcNow
        };

        await _analyticsRepository.TrackEventAsync(analyticsEvent, ct);
        _logger.LogInformation("Analytics event tracked: {EventType} from {IpAddress}", request.EventType, analyticsEvent.IpAddress);

        return Ok(new { message = "Event tracked successfully", eventId = analyticsEvent.Id });
    }

    /// <summary>
    /// GET /api/v1/analytics/summary - returns comprehensive analytics summary (Admin only).
    /// </summary>
    [HttpGet("summary")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetSummary([FromQuery] int days = 30, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 365);
        var pageStats = await _analyticsRepository.GetPageViewStatsAsync(days, ct);
        var contentStats = await _analyticsRepository.GetContentViewStatsAsync(days, ct);
        var uniqueVisitors = await _analyticsRepository.GetUniqueVisitorCountAsync(days, ct);
        var eventCountByType = await _analyticsRepository.GetEventCountByTypeAsync(days, ct);

        return Ok(new AnalyticsSummaryDto
        {
            TotalPageViews = eventCountByType.GetValueOrDefault("page_view", 0),
            UniqueVisitors = uniqueVisitors,
            TotalContentViews = eventCountByType.GetValueOrDefault("content_view", 0),
            AverageSessionDuration = 0,
            TopPages = pageStats.Select(p => new PageViewDto
            {
                PagePath = p.PagePath ?? "/",
                ViewCount = p.ViewCount,
                UniqueVisitors = p.UniqueVisitors
            }).ToList(),
            TopContent = contentStats.Select(c => new ContentViewDto
            {
                ContentSection = c.ContentSection ?? "unknown",
                ViewCount = c.ViewCount,
                UniqueVisitors = c.UniqueVisitors
            }).ToList(),
            PeriodDays = days
        });
    }

    private Guid? GetUserId()
    {
        var userIdClaim = User.FindFirst("sub")?.Value ?? User.FindFirst("userId")?.Value;
        if (Guid.TryParse(userIdClaim, out var userId))
        {
            return userId;
        }
        return null;
    }

    private string? GetUserType()
    {
        return User.FindFirst("userType")?.Value ?? User.FindFirst("role")?.Value;
    }
}
