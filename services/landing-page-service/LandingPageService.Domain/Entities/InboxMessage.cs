// filepath: LandingPageService.Domain/Entities/InboxMessage.cs
// layer:    Domain / Entities
// purpose:  Consumer staging row for events landing-page-service receives from other services

namespace LandingPageService.Domain.Entities;

/// <summary>
/// A row in the landing_page.inbox_messages table. Written by the poller when it
/// receives an event from a producer service. Deduplicated on EventId.
/// </summary>
/// <remarks>
/// Maps to DDL script 020. The inbox is a journal, not a mutable entity: it has no
/// is_active, is_archived, is_deleted, version, or updated_at column. Rows are inserted
/// once and either remain unprocessed or are marked processed once. Payload is a jsonb
/// column. SourceService is required: a missing source is a defect.
/// </remarks>
public sealed class InboxMessage
{
    /// <summary>Primary key. The row identity, distinct from the event identity.</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The publisher event UUID. Unique across the table. The dedup key: at most one
    /// row per event. Never invented client-side.
    /// </summary>
    public Guid EventId { get; set; }

    /// <summary>Namespaced event type, for example landing.intro.created.</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>Routing key. Usually mirrors event_type. Nullable.</summary>
    public string? RoutingKey { get; set; }

    /// <summary>Identity of the producer service, for example auth-service.</summary>
    public string SourceService { get; set; } = string.Empty;

    /// <summary>The event envelope as received. Stored as jsonb.</summary>
    public string Payload { get; set; } = string.Empty;

    /// <summary>When the row was received and staged.</summary>
    public DateTime ReceivedAt { get; set; }

    /// <summary>
    /// True after the domain side-effect is committed and the producer has been ACKed.
    /// Never set to true before the handler commits.
    /// </summary>
    public bool Processed { get; set; }

    /// <summary>Set when Processed flips to true. Consistency enforced by a CHECK.</summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>Number of failed processing attempts.</summary>
    public int RetryCount { get; set; }

    /// <summary>Last handler failure message. Null when the row is healthy.</summary>
    public string? Error { get; set; }

    /// <summary>When the row was created.</summary>
    public DateTime CreatedAt { get; set; }
}
