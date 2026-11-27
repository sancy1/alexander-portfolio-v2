// filepath: LandingPageService.API/DTOs/OutboxMessageDto.cs
// layer:    API / DTOs
// purpose:  The five-field wire shape returned by GET /api/v1/outbox/pending

namespace LandingPageService.API.DTOs;

/// <summary>
/// One message as returned by the pending endpoint. Exactly five fields - adding a
/// sixth breaks the Go consumer, which decodes this into a fixed struct.
/// </summary>
/// <remarks>
/// The property named Id carries the event identity, not the outbox row primary key.
/// The consumer uses this value as the dedup key when inserting into its inbox. Do not
/// "correct" this to be the row PK; the wire contract is the event id.
/// </remarks>
public sealed class OutboxMessageDto
{
    /// <summary>The event id. Maps from OutboxMessage.EventId, not OutboxMessage.Id.</summary>
    public Guid Id { get; set; }

    /// <summary>Namespaced event type, for example landing.intro.created.</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>Routing key. Usually mirrors event_type.</summary>
    public string RoutingKey { get; set; } = string.Empty;

    /// <summary>The full event envelope serialized as a JSON string.</summary>
    public string Payload { get; set; } = string.Empty;

    /// <summary>When the outbox row was created.</summary>
    public DateTime CreatedAt { get; set; }
}
