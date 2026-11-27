// filepath: LandingPageService.API/DTOs/AnalyticsDtos.cs
// layer:    API / DTOs
// purpose:  Data transfer objects for analytics tracking

namespace LandingPageService.API.DTOs;

/// <summary>
/// DTO for analytics event tracking.
/// </summary>
public sealed class TrackEventRequest
{
    /// <summary>Event type (page_view, content_view, click, scroll).</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>Page path.</summary>
    public string? PagePath { get; set; }

    /// <summary>Content section identifier.</summary>
    public string? ContentSection { get; set; }

    /// <summary>Session ID.</summary>
    public string? SessionId { get; set; }

    /// <summary>Additional metadata.</summary>
    public object? Metadata { get; set; }
}

/// <summary>
/// DTO for analytics summary responses.
/// </summary>
public sealed class AnalyticsSummaryDto
{
    /// <summary>Total page views.</summary>
    public long TotalPageViews { get; set; }

    /// <summary>Unique visitors.</summary>
    public long UniqueVisitors { get; set; }

    /// <summary>Total content views.</summary>
    public long TotalContentViews { get; set; }

    /// <summary>Average session duration in seconds.</summary>
    public double AverageSessionDuration { get; set; }

    /// <summary>Top pages.</summary>
    public List<PageViewDto> TopPages { get; set; } = new();

    /// <summary>Top content sections.</summary>
    public List<ContentViewDto> TopContent { get; set; } = new();

    /// <summary>Time period for this summary.</summary>
    public int PeriodDays { get; set; }
}

/// <summary>
/// DTO for page view statistics.
/// </summary>
public sealed class PageViewDto
{
    /// <summary>Page path.</summary>
    public string PagePath { get; set; } = string.Empty;

    /// <summary>View count.</summary>
    public long ViewCount { get; set; }

    /// <summary>Unique visitors.</summary>
    public long UniqueVisitors { get; set; }
}

/// <summary>
/// DTO for content view statistics.
/// </summary>
public sealed class ContentViewDto
{
    /// <summary>Content section.</summary>
    public string ContentSection { get; set; } = string.Empty;

    /// <summary>View count.</summary>
    public long ViewCount { get; set; }

    /// <summary>Unique visitors.</summary>
    public long UniqueVisitors { get; set; }
}
