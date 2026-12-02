// filepath: ProjectService.API/Controllers/EventsController.cs
// layer:    API / Controllers
// purpose:  Inbound event ingest endpoint — push path for auth-service EventRoutes
//           fan-out and any future producer. API-key auth, inbox staging, dispatch.

using System.Text.Json;
using ProjectService.Application.Interfaces.Events;
using ProjectService.Application.Interfaces.Messaging;
using ProjectService.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace ProjectService.API.Controllers;

/// <summary>
/// Receives inbound events from producer services. The primary consumer today is
/// auth-service's EventDispatcher (EventRoutes push); the AuthInboxPollerJob covers
/// the pull path. Both converge on the same inbox → registry → handler pipeline.
/// </summary>
/// <remarks>
/// Auth: X-Api-Key header (INTER_SERVICE_API_KEY), same contract as the outbox
/// endpoints. The body is the raw EventEnvelope JSON exactly as the producer
/// serialized it — stored verbatim in inbox_messages.payload (jsonb).
/// Idempotent: a duplicate eventId returns 200 with duplicate=true and is not
/// re-dispatched.
/// </remarks>
[ApiController]
[Route("api/v1/events")]
[Produces("application/json")]
[RequestSizeLimit(maxEventBodyBytes)]
public sealed class EventsController : ControllerBase
{
    // Cap inbound event bodies to prevent memory exhaustion from oversized payloads.
    private const long maxEventBodyBytes = 1024 * 1024; // 1 MiB

    private readonly IInboxProcessor _inbox;
    private readonly IEventHandlerRegistry _registry;
    private readonly IConfiguration _configuration;
    private readonly ILogger<EventsController> _logger;

    /// <summary>Creates the controller.</summary>
    public EventsController(
        IInboxProcessor inbox,
        IEventHandlerRegistry registry,
        IConfiguration configuration,
        ILogger<EventsController> logger)
    {
        _inbox = inbox;
        _registry = registry;
        _configuration = configuration;
        _logger = logger;
    }

    private bool ValidateApiKey(out string identity)
    {
        identity = "";
        if (!Request.Headers.TryGetValue("X-Api-Key", out var extractedApiKey))
        {
            return false;
        }

        var legacyKey = Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY")
            ?? _configuration["InterService:ApiKey"];
        if (string.IsNullOrWhiteSpace(legacyKey)
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_NOTIFICATION"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_AUTH")))
        {
            _logger.LogError("No inter-service API keys are configured. All event ingest requests will be rejected.");
            return false;
        }

        return InterServiceAuth.TryAuthenticate(extractedApiKey.ToString(), legacyKey, out identity);
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length) return false;
        var diff = 0;
        for (var i = 0; i < a.Length; i++)
        {
            diff |= a[i] ^ b[i];
        }
        return diff == 0;
    }

    /// <summary>
    /// POST /api/v1/events/inbound — stage and dispatch one event envelope.
    /// </summary>
    [HttpPost("inbound")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Inbound(CancellationToken ct)
    {
        if (!ValidateApiKey(out var identity))
        {
            _logger.LogWarning("Unauthorized event ingest attempt from {RemoteIp}", HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        // Event ingest is reserved for producers (auth-service). Reject legacy shared key
        // (empty identity) and any non-auth-service identity. Per-consumer keys are required.
        if (identity.Length == 0)
        {
            _logger.LogWarning("Rejected event ingest from legacy shared key ({RemoteIp})", HttpContext.Connection.RemoteIpAddress);
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Legacy shared key not accepted for event ingest. Use per-consumer API key." });
        }
        if (identity != "auth-service")
        {
            _logger.LogWarning("Rejected event ingest from non-producer identity {Identity} ({RemoteIp})", identity, HttpContext.Connection.RemoteIpAddress);
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Caller is not a registered event producer" });
        }

        string rawBody;
        using (var reader = new StreamReader(Request.Body))
        {
            rawBody = await reader.ReadToEndAsync(ct);
        }

        if (rawBody.Length > maxEventBodyBytes)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, new { error = "Event payload exceeds 1 MiB limit" });
        }

        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return BadRequest(new { error = "Empty body" });
        }

        Guid eventId;
        string eventType;
        string? routingKey = null;
        string? sourceService = null;
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            var root = doc.RootElement;

            if (!root.TryGetProperty("eventId", out var eidProp)
                || !Guid.TryParse(eidProp.GetString(), out eventId))
            {
                return BadRequest(new { error = "Missing or invalid eventId" });
            }

            eventType = root.TryGetProperty("eventType", out var etProp)
                ? etProp.GetString() ?? string.Empty
                : string.Empty;
            if (string.IsNullOrWhiteSpace(eventType))
            {
                return BadRequest(new { error = "Missing eventType" });
            }

            if (root.TryGetProperty("routingKey", out var rkProp)) routingKey = rkProp.GetString();
            if (root.TryGetProperty("sourceService", out var ssProp)) sourceService = ssProp.GetString();
        }
        catch (JsonException ex)
        {
            return BadRequest(new { error = $"Invalid JSON: {ex.Message}" });
        }

        var row = new InboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            EventType = eventType,
            RoutingKey = routingKey,
            SourceService = string.IsNullOrWhiteSpace(sourceService) ? "unknown" : sourceService,
            Payload = rawBody,
            ReceivedAt = DateTime.UtcNow,
            Processed = false,
            RetryCount = 0,
            CreatedAt = DateTime.UtcNow
        };

        var inserted = await _inbox.InsertIfNotExistsAsync(row, ct);
        if (!inserted)
        {
            return Ok(new { received = true, duplicate = true, eventId, eventType });
        }

        try
        {
            await _registry.DispatchAsync(row, ct);
            await _inbox.MarkAsProcessedAsync(row.EventId, null, ct);
            return Ok(new { received = true, duplicate = false, processed = true, eventId, eventType });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dispatch failed for inbound event {EventId} ({EventType}).", eventId, eventType);
            await _inbox.MarkAsProcessedAsync(row.EventId, ex.Message, ct);
            // Return 200 anyway: the event is safely staged in the inbox and will be
            // retried from the backlog. A 5xx would make the producer retry and hit
            // the dedup path — same outcome, more noise.
            return Ok(new { received = true, duplicate = false, processed = false, eventId, eventType, error = ex.Message });
        }
    }
}
