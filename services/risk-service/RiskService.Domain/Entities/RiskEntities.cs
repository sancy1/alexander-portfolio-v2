// File: RiskService.Domain/Entities/RiskEntities.cs
// layer:    Domain / Entities
// purpose:  Stub risk-domain entities (S03 skeleton). Full schema + rules engine
//           land in S06 per BLOG_AI_IMPLEMENTATION_PLAN.md.
// spec:     v2.1 section 7.3 subset.

namespace RiskService.Domain.Entities;

/// <summary>Raw risk signal ingestion record (async events endpoint).</summary>
public sealed class RiskEvent
{
    public Guid Id { get; set; }
    public string Service { get; set; } = string.Empty;
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? ResourceId { get; set; }
    public string? IpAddress { get; set; }
    public string? RequestId { get; set; }
    public string? SignalsJson { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Synchronous decision record returned by POST /api/v1/risk/decisions.</summary>
public sealed class RiskDecision
{
    public Guid Id { get; set; }
    public string Service { get; set; } = string.Empty;
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? ResourceId { get; set; }
    /// <summary>allow | throttle | challenge | quarantine | deny</summary>
    public string Decision { get; set; } = "allow";
    public int RiskScore { get; set; }
    public string? ReasonCodesJson { get; set; }
    public string? PolicyVersion { get; set; }
    public int? RetryAfterSeconds { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Configurable rule row (velocity, failure counters, etc.).</summary>
public sealed class RiskRule
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public int Threshold { get; set; }
    public int WindowSeconds { get; set; }
    public string Decision { get; set; } = "throttle";
    public bool Enabled { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>Temporary suspension of an actor/service.</summary>
public sealed class Suspension
{
    public Guid Id { get; set; }
    public Guid? ActorId { get; set; }
    public string? Service { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }
    public bool Lifted { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Security incident raised by anomaly detection (S42).</summary>
public sealed class SecurityIncident
{
    public Guid Id { get; set; }
    public string Service { get; set; } = string.Empty;
    public string? Action { get; set; }
    public string Severity { get; set; } = "medium";   // low|medium|high|critical
    public string Summary { get; set; } = string.Empty;
    public string? DetailsJson { get; set; }
    public string Status { get; set; } = "open";        // open|investigating|resolved|dismissed
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}

/// <summary>Human review workflow item linked to an incident or decision (S42).</summary>
public sealed class ReviewCase
{
    public Guid Id { get; set; }
    public Guid? IncidentId { get; set; }
    public Guid? ActorId { get; set; }
    public string? Service { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = "open";        // open|in_review|resolved|dismissed
    public string? Resolution { get; set; }
    public Guid? AssignedTo { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
