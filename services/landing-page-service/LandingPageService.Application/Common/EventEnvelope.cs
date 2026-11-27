// filepath: LandingPageService.Application/Common/EventEnvelope.cs
// layer:    Application / Common
// purpose:  Standardized event envelope wrapping every outbox payload landing-page-service emits

using System.Text.Json.Serialization;

namespace LandingPageService.Application.Common;

/// <summary>
/// The wire envelope for every event emitted by landing-page-service. Eleven fields,
/// camelCase on the wire, ISO-8601 UTC timestamps. Serialized into the payload column
/// of the outbox row and returned verbatim as the payload string by the pending endpoint.
/// </summary>
/// <remarks>
/// This envelope is a deliberate superset of auth-service's EventEnvelope: it carries
/// an additional priority field. Do not remove priority to "match" auth-service; the
/// field is part of the landing-page-service wire contract. Property names on the wire
/// are pinned with JsonPropertyName and must not be changed without a contract revision.
/// </remarks>
public sealed class EventEnvelope
{
    /// <summary>Unique identifier for this event instance. Never client-supplied.</summary>
    [JsonPropertyName("eventId")]
    public string EventId { get; init; } = Guid.NewGuid().ToString();

    /// <summary>Namespaced event type, for example landing.intro.created.</summary>
    [JsonPropertyName("eventType")]
    public string EventType { get; init; } = string.Empty;

    /// <summary>Fixed to landing-page-service.</summary>
    [JsonPropertyName("sourceService")]
    public string SourceService { get; init; } = "landing-page-service";

    /// <summary>UTC instant the event occurred.</summary>
    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;

    /// <summary>Schema version of the envelope. Currently 1.0.</summary>
    [JsonPropertyName("version")]
    public string Version { get; init; } = "1.0";

    /// <summary>The user this event concerns. Null when not applicable.</summary>
    [JsonPropertyName("userId")]
    public string? UserId { get; init; }

    /// <summary>The user type (admin, social-user, system). Null when not applicable.</summary>
    [JsonPropertyName("userType")]
    public string? UserType { get; init; }

    /// <summary>Priority hint. Defaults to normal; set to high on deletes and publishes.</summary>
    [JsonPropertyName("priority")]
    public string Priority { get; init; } = "normal";

    /// <summary>Optional correlation id from the ambient request context.</summary>
    [JsonPropertyName("correlationId")]
    public string? CorrelationId { get; init; }

    /// <summary>Optional event id of the inbox event that caused this one.</summary>
    [JsonPropertyName("causationId")]
    public string? CausationId { get; init; }

    /// <summary>The domain-specific body. Shape differs per event type.</summary>
    [JsonPropertyName("payload")]
    public object? Payload { get; init; }
}
