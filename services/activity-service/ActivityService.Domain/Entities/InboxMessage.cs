// File: ActivityService.Domain/Entities/InboxMessage.cs
// Purpose: Consumer staging row for events activity-service receives from other services.

namespace ActivityService.Domain.Entities;

/// <summary>
/// A row in the activity.inbox_messages table. Written when an inbound event is received
/// (outbox poller). Deduplicated on (SourceService, EventId).
/// </summary>
public sealed class InboxMessage
{
    public Guid Id { get; set; }

    /// <summary>The publisher event UUID.</summary>
    public Guid EventId { get; set; }

    /// <summary>Namespaced event type, e.g. post.published.</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>Routing key. Usually mirrors event_type. Nullable.</summary>
    public string? RoutingKey { get; set; }

    /// <summary>Identity of the producer service.</summary>
    public string SourceService { get; set; } = string.Empty;

    /// <summary>The event envelope as received. Stored as jsonb.</summary>
    public string Payload { get; set; } = string.Empty;

    /// <summary>When the row was received and staged.</summary>
    public DateTime ReceivedAt { get; set; }

    /// <summary>True after the projection has committed.</summary>
    public bool Processed { get; set; }

    /// <summary>Set when Processed flips to true.</summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>Number of failed processing attempts.</summary>
    public int RetryCount { get; set; }

    /// <summary>Last processing failure message.</summary>
    public string? Error { get; set; }

    /// <summary>When the row was created.</summary>
    public DateTime CreatedAt { get; set; }
}
