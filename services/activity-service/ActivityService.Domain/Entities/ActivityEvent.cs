// File: ActivityService.Domain/Entities/ActivityEvent.cs
// Purpose: One row in activity.activity_events — a projected, user-facing timeline entry.

namespace ActivityService.Domain.Entities;

/// <summary>
/// An immutable activity timeline entry projected from a source-service event.
/// Append-only: rows are inserted once and never updated (except retention deletes).
/// </summary>
public sealed class ActivityEvent
{
    public Guid Id { get; set; }

    /// <summary>The user who performed the action (actor).</summary>
    public Guid UserId { get; set; }

    /// <summary>reading | writing | social | ai | system</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Fine-grained kind, e.g. post_published, comment_posted, entry_created.</summary>
    public string Subtype { get; set; } = string.Empty;

    /// <summary>Rendered headline, e.g. Published "X". Plain text — frontend escapes.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Secondary context line, e.g. "2.1K views · System Design".</summary>
    public string? Meta { get; set; }

    /// <summary>For social events: who performed it (usually == UserId).</summary>
    public Guid? ActorId { get; set; }

    /// <summary>post | comment | user | entry | draft | media | section</summary>
    public string? TargetType { get; set; }

    /// <summary>Identifier of the target within its service.</summary>
    public string? TargetId { get; set; }

    /// <summary>Display name of the target for rendering without extra lookups.</summary>
    public string? TargetLabel { get; set; }

    /// <summary>auth-service | blog-service | record-service | ai-studio | ...</summary>
    public string SourceService { get; set; } = string.Empty;

    /// <summary>Original envelope eventId — dedup key with SourceService.</summary>
    public string SourceEventId { get; set; } = string.Empty;

    /// <summary>Original event type for re-classification without re-ingesting.</summary>
    public string SourceEventType { get; set; } = string.Empty;

    /// <summary>Raw event payload jsonb — never returned by the API.</summary>
    public string? Payload { get; set; }

    /// <summary>When the activity occurred (source event timestamp).</summary>
    public DateTime CreatedAt { get; set; }
}
