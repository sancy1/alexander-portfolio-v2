// filepath: ProjectService.API/Controllers/OutboxController.cs
// layer:    API / Controllers
// purpose:  Inter-service endpoints for consumers to poll and acknowledge outbox messages

using ProjectService.API.DTOs;
using ProjectService.Domain.Entities;
using ProjectService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ProjectService.API.Controllers;

/// <summary>
/// The polling surface consumed by notification-service and future consumers. Both
/// endpoints are protected by X-Api-Key. Responses are plain JSON objects, not the
/// ApiPilot envelope, matching the wire contract every producer in the ecosystem uses.
/// </summary>
/// <remarks>
/// The pending response contains exactly five fields per message. Adding a field breaks
/// the Go consumer. The ack endpoint targets rows by event id, not by row primary key.
/// No fallback API key is configured: if InterService:ApiKey is missing from
/// configuration, every request is rejected with 401. A default key would be a defect.
/// </remarks>
[ApiController]
[Route("api/v1/outbox")]
[Produces("application/json")]
public sealed class OutboxController : ControllerBase
{
    private readonly AppDbContext _dbContext;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OutboxController> _logger;

    /// <summary>Creates the controller.</summary>
    /// <param name="dbContext">The scoped database context.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="logger">The logger.</param>
    public OutboxController(
        AppDbContext dbContext,
        IConfiguration configuration,
        ILogger<OutboxController> logger)
    {
        _dbContext = dbContext;
        _configuration = configuration;
        _logger = logger;
    }

    private string? GetLegacyApiKey()
    {
        var configured = Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY")
            ?? _configuration["InterService:ApiKey"];
        return string.IsNullOrWhiteSpace(configured) ? null : configured;
    }

    private bool ValidateApiKey(out string identity)
    {
        identity = "";
        if (!Request.Headers.TryGetValue("X-Api-Key", out var extractedApiKey))
        {
            return false;
        }

        var legacyKey = GetLegacyApiKey();
        if (legacyKey == null && !HasAnyConsumerKey())
        {
            _logger.LogError("No inter-service API keys are configured. All outbox requests will be rejected.");
            return false;
        }

        return InterServiceAuth.TryAuthenticate(extractedApiKey.ToString(), legacyKey, out identity);
    }

    private static bool HasAnyConsumerKey()
    {
        return !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_NOTIFICATION"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_AUTH"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_BLOG"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_RECORD"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_PROJECT"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_LANDING"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_AI"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY_ACTIVITY"));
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
    /// Known downstream consumers. The consumer identifier is a trust boundary:
    /// only registered consumers may poll or ack, preventing impersonation and
    /// suppression of another consumer's event delivery.
    /// </summary>
    private static readonly HashSet<string> AllowedConsumers = new(StringComparer.Ordinal)
    {
        "notification-service",
        "ai-studio",
        "activity-service"
    };

    private const int MaxAckBatchSize = 500;
    private const int MaxConsumerLength = 100;

    private static bool IsAllowedConsumer(string? consumer)
    {
        return !string.IsNullOrWhiteSpace(consumer)
            && consumer.Length <= MaxConsumerLength
            && AllowedConsumers.Contains(consumer);
    }

    /// <summary>
    /// GET /api/v1/outbox/pending?consumer=X&amp;limit=N - returns unprocessed outbox rows for a specific consumer.
    /// </summary>
    [HttpGet("pending")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPending(
        [FromQuery] string consumer = "default",
        [FromQuery] int limit = 20,
        CancellationToken ct = default)
    {
        if (!ValidateApiKey(out var identity))
        {
            _logger.LogWarning("Unauthorized outbox poll attempt from {RemoteIpAddress}", HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        // Cap limit to prevent data dump / DoS
        limit = Math.Clamp(limit, 1, 100);

        // Bind consumer to the authenticated caller identity.
        consumer = InterServiceAuth.BindConsumer(identity, consumer);
        if (string.IsNullOrWhiteSpace(consumer))
        {
            _logger.LogWarning("Rejected outbox poll: consumer identity mismatch {Consumer} from {RemoteIpAddress}", consumer, HttpContext.Connection.RemoteIpAddress);
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Consumer identity mismatch" });
        }

        if (!IsAllowedConsumer(consumer))
        {
            _logger.LogWarning("Rejected outbox poll for unknown consumer {Consumer} from {RemoteIpAddress}", consumer, HttpContext.Connection.RemoteIpAddress);
            return BadRequest(new { error = "Unknown consumer" });
        }

        // Get messages that haven't been processed by this consumer
        var messages = await _dbContext.OutboxMessages
            .AsNoTracking()
            .Where(m => !m.IsProcessed)
            .Where(m => !_dbContext.OutboxMessageConsumers
                .Any(c => c.OutboxMessageId == m.Id && c.ConsumerId == consumer && c.ProcessedAt != null))
            .OrderBy(m => m.CreatedAt)
            .Take(limit)
            .Select(m => new OutboxMessageDto
            {
                Id = m.EventId,
                EventType = m.EventType,
                RoutingKey = m.RoutingKey,
                Payload = m.Payload,
                CreatedAt = m.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(new { messages = messages, count = messages.Count });
    }

    /// <summary>
    /// POST /api/v1/outbox/ack - marks the given event ids as processed for a specific consumer.
    /// </summary>
    [HttpPost("ack")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Acknowledge([FromBody] AcknowledgeRequest request, CancellationToken ct = default)
    {
        if (!ValidateApiKey(out var identity))
        {
            _logger.LogWarning("Unauthorized outbox ack attempt from {RemoteIpAddress}", HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        // Bind consumer to the authenticated caller identity.
        var boundConsumer = InterServiceAuth.BindConsumer(identity, request.Consumer);
        if (string.IsNullOrWhiteSpace(boundConsumer))
        {
            _logger.LogWarning("Rejected outbox ack: consumer identity mismatch {Consumer} from {RemoteIpAddress}", request.Consumer, HttpContext.Connection.RemoteIpAddress);
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Consumer identity mismatch" });
        }
        request.Consumer = boundConsumer;

        if (request.MessageIds is null || request.MessageIds.Count == 0)
        {
            return BadRequest(new { error = "MessageIds cannot be empty" });
        }

        if (request.MessageIds.Count > MaxAckBatchSize)
        {
            return BadRequest(new { error = $"MessageIds cannot exceed {MaxAckBatchSize} per request" });
        }

        if (!IsAllowedConsumer(request.Consumer))
        {
            _logger.LogWarning("Rejected outbox ack for unknown consumer {Consumer} from {RemoteIpAddress}", request.Consumer, HttpContext.Connection.RemoteIpAddress);
            return BadRequest(new { error = "Unknown consumer" });
        }

        var now = DateTime.UtcNow;

        // Batch-load all referenced messages in one query (avoids N+1).
        var messages = await _dbContext.OutboxMessages
            .Where(m => request.MessageIds.Contains(m.EventId))
            .ToListAsync(ct);
        var messageByEventId = messages.ToDictionary(m => m.EventId, m => m);

        var messageIds = messages.Select(m => m.Id).ToList();
        var existingConsumers = await _dbContext.OutboxMessageConsumers
            .Where(c => messageIds.Contains(c.OutboxMessageId) && c.ConsumerId == request.Consumer)
            .ToListAsync(ct);
        var consumerByMessageId = existingConsumers.ToDictionary(c => c.OutboxMessageId);

        var acknowledgedCount = 0;

        foreach (var eventId in request.MessageIds)
        {
            if (!messageByEventId.TryGetValue(eventId, out var message))
            {
                continue; // Skip non-existent messages
            }

            if (consumerByMessageId.TryGetValue(message.Id, out var existingConsumer))
            {
                // Update existing consumer record
                existingConsumer.ProcessedAt = now;
            }
            else
            {
                // Create new consumer tracking record
                var consumerRecord = new OutboxMessageConsumer
                {
                    Id = Guid.NewGuid(),
                    OutboxMessageId = message.Id,
                    ConsumerId = request.Consumer,
                    ProcessedAt = now,
                    CreatedAt = now
                };
                _dbContext.OutboxMessageConsumers.Add(consumerRecord);
                consumerByMessageId[message.Id] = consumerRecord;
            }

            acknowledgedCount++;
        }

        await _dbContext.SaveChangesAsync(ct);

        _logger.LogInformation("Acknowledged {Count} outbox messages for consumer {Consumer}", acknowledgedCount, request.Consumer);

        return Ok(new { acknowledged = acknowledgedCount });
    }

    /// <summary>
    /// GET /api/v1/outbox/status?consumer=X - returns processing status for a specific consumer.
    /// </summary>
    [HttpGet("status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetConsumerStatus(
        [FromQuery] string consumer = "default",
        CancellationToken ct = default)
    {
        if (!ValidateApiKey(out var identity))
        {
            _logger.LogWarning("Unauthorized outbox status attempt from {RemoteIpAddress}", HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        // Bind consumer to the authenticated caller identity.
        consumer = InterServiceAuth.BindConsumer(identity, consumer);
        if (string.IsNullOrWhiteSpace(consumer))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Consumer identity mismatch" });
        }

        if (!IsAllowedConsumer(consumer))
        {
            return BadRequest(new { error = "Unknown consumer" });
        }

        var totalMessages = await _dbContext.OutboxMessages.CountAsync(ct);
        var processedByConsumer = await _dbContext.OutboxMessageConsumers
            .CountAsync(c => c.ConsumerId == consumer && c.ProcessedAt != null, ct);
        var pendingForConsumer = totalMessages - processedByConsumer;

        return Ok(new
        {
            consumer = consumer,
            totalMessages = totalMessages,
            processed = processedByConsumer,
            pending = pendingForConsumer,
            lastProcessedAt = await _dbContext.OutboxMessageConsumers
                .Where(c => c.ConsumerId == consumer && c.ProcessedAt != null)
                .OrderByDescending(c => c.ProcessedAt)
                .Select(c => c.ProcessedAt)
                .FirstOrDefaultAsync(ct)
        });
    }
}
