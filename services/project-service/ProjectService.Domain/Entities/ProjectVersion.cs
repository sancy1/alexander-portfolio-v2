// File: ProjectService.Domain/Entities/ProjectVersion.cs
// layer:    Domain / Entities
// purpose:  Immutable snapshot of a project's full state at publish time —
//           enables rollback and audit of what was live when.

namespace ProjectService.Domain.Entities;

/// <summary>A point-in-time snapshot of a project, created on publish.</summary>
public sealed class ProjectVersion
{
    public Guid Id { get; set; }

    /// <summary>Project this snapshot belongs to.</summary>
    public Guid ProjectId { get; set; }

    /// <summary>Monotonic version number per project (1, 2, 3...).</summary>
    public int VersionNumber { get; set; }

    /// <summary>Full project state serialized as jsonb (all mutable fields).</summary>
    public string Snapshot { get; set; } = string.Empty;

    /// <summary>Admin user id who triggered the publish.</summary>
    public Guid CreatedBy { get; set; }

    /// <summary>Optional note (e.g. "initial publish", "rollback source").</summary>
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; }
}
