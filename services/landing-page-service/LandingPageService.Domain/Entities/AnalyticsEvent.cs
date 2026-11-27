// filepath: LandingPageService.Domain/Entities/AnalyticsEvent.cs
// layer:    Domain / Entities
// purpose:  Tracks analytics events for the landing page (page views, content views, etc.)

namespace LandingPageService.Domain.Entities;

/// <summary>
/// An analytics event tracked for the landing page. Records page views,
/// content interactions, and other user behavior metrics.
/// </summary>
public sealed class AnalyticsEvent
{
    /// <summary>Primary key.</summary>
    public Guid Id { get; set; }

    /// <summary>Event type (page_view, content_view, click, scroll, etc.).</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>Page or section identifier.</summary>
    public string? PagePath { get; set; }

    /// <summary>Content section identifier (intro, identity, story, etc.).</summary>
    public string? ContentSection { get; set; }

    /// <summary>Session ID for grouping related events.</summary>
    public string? SessionId { get; set; }

    /// <summary>User ID if authenticated.</summary>
    public Guid? UserId { get; set; }

    /// <summary>User type (admin, user, anonymous).</summary>
    public string? UserType { get; set; }

    /// <summary>IP address of the visitor.</summary>
    public string? IpAddress { get; set; }

    /// <summary>User agent string.</summary>
    public string? UserAgent { get; set; }

    /// <summary>Referrer URL.</summary>
    public string? Referrer { get; set; }

    /// <summary>Additional event metadata as JSON.</summary>
    public string? Metadata { get; set; }

    /// <summary>When the event occurred.</summary>
    public DateTime EventTime { get; set; } = DateTime.UtcNow;

    /// <summary>When the record was created.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
