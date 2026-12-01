// File: ProjectService.Domain/Entities/ProjectAuditLog.cs
// layer:    Domain / Entities
// purpose:  Append-only audit trail for every admin mutation on projects and
//           categories — who did what, when, with before/after summaries.

namespace ProjectService.Domain.Entities;

/// <summary>One audit entry per admin mutation.</summary>
public sealed class ProjectAuditLog
{
    public Guid Id { get; set; }

    /// <summary>Entity kind: "project" | "category" | "demo_session".</summary>
    public string EntityType { get; set; } = string.Empty;

    /// <summary>Id of the mutated entity.</summary>
    public Guid EntityId { get; set; }

    /// <summary>Action: created | updated | deleted | published | unpublished | archived | restored | reordered.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>Admin user id who performed the action.</summary>
    public Guid ActorId { get; set; }

    /// <summary>Optional human-readable summary (e.g. project slug + changed fields).</summary>
    public string? Summary { get; set; }

    /// <summary>Changed field names or before/after diff as jsonb.</summary>
    public string? Details { get; set; }

    /// <summary>Client IP at time of action (for security review).</summary>
    public string? IpAddress { get; set; }

    public DateTime CreatedAt { get; set; }
}
