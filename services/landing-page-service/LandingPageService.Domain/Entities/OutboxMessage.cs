// filepath: LandingPageService.Domain/Entities/OutboxMessage.cs
// layer:    Domain / Entities
// purpose:  Transactional outbox row emitted inside the same DB transaction as the domain mutation

namespace LandingPageService.Domain.Entities;

/// <summary>
/// A row in the landing_page.outbox_messages table. Written inside the same database
/// transaction as the domain mutation that triggered the event. Never written outside
/// that transaction. Never read directly by the HTTP response path.
/// </summary>
/// <remarks>
/// Maps to DDL script 021. The broker is fixed to "api" and source_service is fixed to
/// "landing-page-service" by CHECK constraints in the database. IsProcessed is a plain
/// boolean column, not a computed one. Payload, ErrorDetails, and Headers are jsonb columns.
/// </remarks>
public sealed class OutboxMessage
{
    /// <summary>Primary key. The row identity, distinct from the event identity.</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The public event UUID. Unique across the table. Mirrored into the payload envelope
    /// as eventId. Consumers dedup on this value.
    /// </summary>
    public Guid EventId { get; set; }

    /// <summary>Namespaced event type, for example landing.intro.created.</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>Usually mirrors event_type. Reserved for future routing nuance.</summary>
    public string RoutingKey { get; set; } = string.Empty;

    /// <summary>Always "api". CHECK-locked by the database.</summary>
    public string Broker { get; set; } = string.Empty;

    /// <summary>Fixed to landing-page-service. CHECK-locked by the database.</summary>
    public string SourceService { get; set; } = string.Empty;

    /// <summary>Optional distributed tracing id.</summary>
    public Guid? CorrelationId { get; set; }

    /// <summary>Optional event_id of the inbox event that caused this outbox event.</summary>
    public Guid? CausationId { get; set; }

    /// <summary>Full event envelope serialized as JSON. Stored as jsonb.</summary>
    public string Payload { get; set; } = string.Empty;

    /// <summary>Size of the payload in bytes. Diagnostic only.</summary>
    public int? PayloadSizeBytes { get; set; }

    /// <summary>True after a consumer has ACKed. Set by the ack endpoint, never by the producer.</summary>
    public bool IsProcessed { get; set; }

    /// <summary>Set when IsProcessed flips to true. Consistency enforced by a CHECK.</summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>Set when the row first became visible to a consumer. Diagnostic only.</summary>
    public DateTime? PublishedAt { get; set; }

    /// <summary>Number of failed delivery attempts.</summary>
    public int RetryCount { get; set; }

    /// <summary>Ceiling on retry attempts before the row is escalated.</summary>
    public int MaxRetries { get; set; }

    /// <summary>Backoff schedule set by the sweeper. Null means ready to send.</summary>
    public DateTime? NextRetryAt { get; set; }

    /// <summary>Human-readable summary of the last delivery failure.</summary>
    public string? LastError { get; set; }

    /// <summary>Structured error context. Stored as jsonb.</summary>
    public string? ErrorDetails { get; set; }

    /// <summary>Reserved for future transport headers. Stored as jsonb.</summary>
    public string Headers { get; set; } = string.Empty;

    /// <summary>Declared delivery guarantee. Always at_least_once for this service.</summary>
    public string DeliveryGuarantee { get; set; } = string.Empty;

    /// <summary>Optimistic locking counter for administrative updates.</summary>
    public int Version { get; set; }

    /// <summary>When the row was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When the row was last updated. Maintained by a database trigger.</summary>
    public DateTime UpdatedAt { get; set; }
}
