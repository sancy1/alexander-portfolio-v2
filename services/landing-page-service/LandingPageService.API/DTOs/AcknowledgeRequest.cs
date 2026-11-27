// filepath: LandingPageService.API/DTOs/AcknowledgeRequest.cs
// layer:    API / DTOs
// purpose:  Request body for POST /api/v1/outbox/ack

using System.Text.Json.Serialization;

namespace LandingPageService.API.DTOs;

/// <summary>
/// The request body posted by a consumer to acknowledge processing. Carries the event
/// ids of the rows whose processing has committed.
/// </summary>
/// <remarks>
/// The wire key is pinned to camelCase messageIds. The list is initialized to empty so
/// the controller only needs to guard against empty, not against null.
/// </remarks>
public sealed class AcknowledgeRequest
{
    /// <summary>The consumer identifier (e.g., notification-service).</summary>
    [JsonPropertyName("consumer")]
    public string Consumer { get; set; } = string.Empty;

    /// <summary>The event ids to mark as processed. Never null.</summary>
    [JsonPropertyName("messageIds")]
    public List<Guid> MessageIds { get; set; } = new();
}
