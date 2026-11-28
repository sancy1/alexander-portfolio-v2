// File: AuthService.API/Controllers/InterServiceOutboxController.cs
// Purpose: Inter-service endpoints for notification-service to poll outbox messages
// Layer: API

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuthService.Application.Interfaces.Persistence;
using AuthService.Domain.Entities;

namespace AuthService.API.Controllers;

[ApiController]
[Route("api/outbox")]
[Produces("application/json")]
public class InterServiceOutboxController : ControllerBase
{
    private readonly IOutboxRepository _outboxRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<InterServiceOutboxController> _logger;
    private readonly string _apiKey;

    public InterServiceOutboxController(
        IOutboxRepository outboxRepository,
        IUnitOfWork unitOfWork,
        ILogger<InterServiceOutboxController> logger,
        IConfiguration configuration)
    {
        _outboxRepository = outboxRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
        // Treat empty/whitespace config values as missing so the env var fallback works.
        var configuredKey = configuration["InterService:ApiKey"];
        _apiKey = !string.IsNullOrWhiteSpace(configuredKey)
            ? configuredKey
            : Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY")
                ?? throw new InvalidOperationException("InterService:ApiKey (or INTER_SERVICE_API_KEY) must be configured.");
    }

    /// <summary>
    /// Known outbox consumers. The consumer identifier is a trust boundary: only
    /// registered consumers may poll or ack, preventing one service from
    /// impersonating another and suppressing its event delivery.
    /// </summary>
    private static readonly HashSet<string> AllowedConsumers = new(StringComparer.Ordinal)
    {
        "notification-service",
        "blog-service"
    };

    private const int MaxAckBatchSize = 500;
    private const int MaxConsumerLength = 100;

    private bool ValidateApiKey()
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var extractedApiKey))
        {
            return false;
        }

        return FixedTimeEquals(extractedApiKey.ToString(), _apiKey);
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
    /// GET /api/outbox/health - Simple availability check for the polling API.
    /// </summary>
    [HttpGet("health")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Health()
    {
        return Ok(new
        {
            status = "healthy",
            service = "auth-service",
            mode = "api-outbox-pull",
            timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// GET /api/outbox/status - Return basic counts for diagnosis.
    /// </summary>
    [HttpGet("status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Status()
    {
        if (!ValidateApiKey())
        {
            _logger.LogWarning("Unauthorized outbox status attempt from {RemoteIpAddress}", HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        var pendingCount = await _outboxRepository.GetPendingCountAsync();
        return Ok(new { status = "ok", pendingCount, mode = "api-outbox-pull" });
    }

    /// <summary>
    /// GET /api/outbox/pending?consumer=X&amp;limit=N - Fetch outbox records.
    /// With consumer: returns messages not yet acked BY THAT consumer (per-consumer
    /// fan-out, S00). Without consumer: legacy global-unprocessed view (notification).
    /// </summary>
    [HttpGet("pending")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPending([FromQuery] int limit = 20, [FromQuery] string? consumer = null)
    {
        if (!ValidateApiKey())
        {
            _logger.LogWarning("Unauthorized outbox poll attempt from {RemoteIpAddress}", HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        if (limit < 1) limit = 1;
        if (limit > 100) limit = 100;

        if (!string.IsNullOrWhiteSpace(consumer) && !IsAllowedConsumer(consumer))
        {
            _logger.LogWarning("Rejected outbox poll for unknown consumer {Consumer} from {RemoteIpAddress}", consumer, HttpContext.Connection.RemoteIpAddress);
            return BadRequest(new { error = "Unknown consumer" });
        }

        List<OutboxMessage> pendingMessages;
        if (!string.IsNullOrWhiteSpace(consumer))
        {
            pendingMessages = await _outboxRepository.GetUnprocessedForConsumerAsync(consumer, limit);
        }
        else
        {
            pendingMessages = await _outboxRepository.GetUnprocessedMessagesAsync(limit);
        }
        
        var response = pendingMessages.Select(m => new OutboxMessageDto
        {
            Id = m.Id,
            EventType = m.EventType,
            RoutingKey = m.RoutingKey,
            Payload = m.Payload,
            CreatedAt = m.CreatedAt
        }).ToList();

        return Ok(new { messages = response, count = response.Count });
    }

    /// <summary>
    /// POST /api/outbox/ack - Acknowledge processing of outbox messages
    /// </summary>
    [HttpPost("ack")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Acknowledge([FromBody] AcknowledgeRequest request)
    {
        if (!ValidateApiKey())
        {
            _logger.LogWarning("Unauthorized outbox ack attempt from {RemoteIpAddress}", HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        if (request.MessageIds == null || !request.MessageIds.Any())
        {
            return BadRequest(new { error = "MessageIds cannot be empty" });
        }

        if (request.MessageIds.Count > MaxAckBatchSize)
        {
            return BadRequest(new { error = $"MessageIds cannot exceed {MaxAckBatchSize} per request" });
        }

        if (!string.IsNullOrWhiteSpace(request.Consumer))
        {
            if (!IsAllowedConsumer(request.Consumer))
            {
                _logger.LogWarning("Rejected outbox ack for unknown consumer {Consumer} from {RemoteIpAddress}", request.Consumer, HttpContext.Connection.RemoteIpAddress);
                return BadRequest(new { error = "Unknown consumer" });
            }

            // Per-consumer ack (S00): records this consumer's acknowledgement only.
            // Does NOT set the global ProcessedAt — other consumers still see the event.
            await _outboxRepository.MarkForConsumerAsync(request.MessageIds, request.Consumer);
            await _unitOfWork.SaveChangesAsync();

            _logger.LogInformation("Consumer {Consumer} acknowledged {Count} outbox messages", request.Consumer, request.MessageIds.Count);
        }
        else
        {
            // Legacy global ack (notification-service path): marks ProcessedAt for everyone.
            await _outboxRepository.MarkMessagesAsProcessedAsync(request.MessageIds);
            await _unitOfWork.SaveChangesAsync();

            _logger.LogInformation("Acknowledged and saved {Count} outbox messages as processed", request.MessageIds.Count);
        }

        return Ok(new { acknowledged = request.MessageIds.Count });
    }

    private static bool IsAllowedConsumer(string consumer)
    {
        return consumer.Length <= MaxConsumerLength && AllowedConsumers.Contains(consumer);
    }
}

// DTOs
public class OutboxMessageDto
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string RoutingKey { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class AcknowledgeRequest
{
    public List<Guid> MessageIds { get; set; } = new();

    /// <summary>
    /// Optional consumer identifier (S00). When present, the ack is recorded
    /// per-consumer and does not affect the global ProcessedAt flag. When absent,
    /// the legacy global ack path is used (notification-service compatibility).
    /// </summary>
    public string? Consumer { get; set; }
}
