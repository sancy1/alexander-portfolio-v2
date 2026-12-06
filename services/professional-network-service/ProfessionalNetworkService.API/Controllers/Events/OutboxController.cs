using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Events;
using ProfessionalNetworkService.Domain.Entities.Events;
using System.Security.Cryptography;
using System.Text;

namespace ProfessionalNetworkService.API.Controllers.Events;

[ApiController]
[Route("api/v1/outbox")]
[EnableRateLimiting("api")]
public class OutboxController : ControllerBase
{
    private readonly IOutboxRepository _outboxRepository;
    private readonly ILogger<OutboxController> _logger;

    public OutboxController(IOutboxRepository outboxRepository, ILogger<OutboxController> logger)
    {
        _outboxRepository = outboxRepository;
        _logger = logger;
    }

    private string? GetLegacyApiKey()
    {
        var configured = Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY");
        return string.IsNullOrWhiteSpace(configured) ? null : configured;
    }

    private bool ValidateApiKey()
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var extractedApiKey))
        {
            return false;
        }

        var legacyKey = GetLegacyApiKey();
        if (legacyKey == null)
        {
            _logger.LogError("No inter-service API key is configured. All outbox requests will be rejected.");
            return false;
        }

        return FixedTimeEquals(extractedApiKey.ToString(), legacyKey);
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        var aBytes = Encoding.UTF8.GetBytes(a);
        var bBytes = Encoding.UTF8.GetBytes(b);
        return aBytes.Length == bBytes.Length && CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }

    [HttpGet("pending")]
    public async Task<ActionResult<object>> GetPending([FromQuery] string? consumer = null, [FromQuery] int limit = 100)
    {
        if (!ValidateApiKey())
        {
            _logger.LogWarning("Unauthorized outbox poll attempt from {RemoteIpAddress}", HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        limit = Math.Clamp(limit, 1, 100);

        var messages = await _outboxRepository.GetPendingAsync(limit);
        
        var response = new
        {
            messages = messages.Select(m => new
            {
                id = m.EventId,
                eventType = m.EventType,
                eventId = m.EventId,
                correlationId = m.CorrelationId,
                causationId = m.CausationId,
                routingKey = m.RoutingKey,
                broker = m.Broker,
                payload = m.Payload,
                payloadSizeBytes = m.PayloadSizeBytes,
                status = m.Status,
                retryCount = m.RetryCount,
                maxRetries = m.MaxRetries,
                nextRetryAt = m.NextRetryAt,
                lastError = m.LastError,
                deliveryGuarantee = m.DeliveryGuarantee,
                isRelay = m.IsRelay,
                createdAt = m.CreatedAt,
                updatedAt = m.UpdatedAt
            }),
            count = messages.Count()
        };

        return Ok(response);
    }

    [HttpPost("ack")]
    public async Task<ActionResult<object>> Acknowledge([FromBody] AckRequest request)
    {
        if (!ValidateApiKey())
        {
            _logger.LogWarning("Unauthorized outbox ack attempt from {RemoteIpAddress}", HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        if (request.MessageIds is null || request.MessageIds.Count == 0)
        {
            return BadRequest(new { error = "MessageIds cannot be empty" });
        }

        if (request.MessageIds.Count > 500)
        {
            return BadRequest(new { error = "MessageIds cannot exceed 500 per request" });
        }

        var results = new List<object>();

        foreach (var messageId in request.MessageIds)
        {
            var success = await _outboxRepository.MarkAsSentAsync(messageId);
            results.Add(new
            {
                messageId,
                success,
                processedAt = DateTime.UtcNow
            });
        }

        _logger.LogInformation("Acknowledged {Count} outbox messages for consumer {Consumer}", results.Count, request.Consumer);

        return Ok(new
        {
            consumer = request.Consumer,
            processedCount = results.Count,
            results
        });
    }

    public class AckRequest
    {
        public string Consumer { get; set; } = string.Empty;
        public List<Guid> MessageIds { get; set; } = new();
    }
}
