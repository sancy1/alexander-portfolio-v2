// File: ProjectService.Domain/Entities/DemoSession.cs
// layer:    Domain / Entities
// purpose:  One interactive demo session on a project detail page — tracks the
//           "Try It Yourself" / live-demo interaction for rate limiting,
//           analytics, and abuse detection.

namespace ProjectService.Domain.Entities;

/// <summary>Lifecycle of a demo session.</summary>
public enum DemoSessionStatus
{
    /// <summary>Session created; awaiting first query.</summary>
    Active = 0,

    /// <summary>Session ended normally (client closed or TTL expired).</summary>
    Closed = 1,

    /// <summary>Session terminated for abuse (rate limit, SSRF block, invalid target).</summary>
    Blocked = 2,
}

/// <summary>A single visitor's interactive demo session against a project.</summary>
public sealed class DemoSession
{
    public Guid Id { get; set; }

    /// <summary>Project being demoed.</summary>
    public Guid ProjectId { get; set; }

    /// <summary>Anonymous visitor id (client-generated UUID, no auth required).</summary>
    public string VisitorId { get; set; } = string.Empty;

    /// <summary>Resolved demo target URL after SSRF validation (null for mock/embed types).</summary>
    public string? TargetUrl { get; set; }

    /// <summary>Demo type at session creation: none | embed | iframe | proxy_chat.</summary>
    public string DemoType { get; set; } = string.Empty;

    /// <summary>Number of queries executed in this session.</summary>
    public int QueryCount { get; set; }

    /// <summary>Session status.</summary>
    public DemoSessionStatus Status { get; set; } = DemoSessionStatus.Active;

    /// <summary>Client IP (hashed or raw per privacy policy) for rate limiting.</summary>
    public string? IpAddress { get; set; }

    /// <summary>User-Agent for analytics.</summary>
    public string? UserAgent { get; set; }

    /// <summary>When the session was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When the session was last active (query executed).</summary>
    public DateTime? LastActiveAt { get; set; }

    /// <summary>When the session was closed/blocked.</summary>
    public DateTime? ClosedAt { get; set; }
}
