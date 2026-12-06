using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Domain.Entities;

namespace SearchService.API.Controllers;

[ApiController]
[Route("api/v1/outbox")]
[EnableRateLimiting("api")]
public class OutboxController : ControllerBase
{
    private readonly ISearchIndexOutboxRepository _outboxRepository;
    private readonly ILogger<OutboxController> _logger;

    public OutboxController(ISearchIndexOutboxRepository outboxRepository, ILogger<OutboxController> logger)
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
        var aBytes = System.Text.Encoding.UTF8.GetBytes(a);
        var bBytes = System.Text.Encoding.UTF8.GetBytes(b);
        return aBytes.Length == bBytes.Length && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }

    [HttpGet("pending")]
    public async Task<ActionResult<IEnumerable<object>>> GetPending([FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        if (!ValidateApiKey())
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        try
        {
            var pendingMessages = await _outboxRepository.GetPendingAsync(limit, cancellationToken);
            
            return Ok(pendingMessages.Select(m => new
            {
                id = m.Id,
                eventType = m.EntityType,
                eventId = m.EntityId,
                payload = m.Payload,
                status = m.Status,
                retryCount = m.RetryCount,
                createdAt = m.CreatedAt
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting pending outbox messages");
            return StatusCode(500, new { error = "An error occurred while getting pending messages" });
        }
    }

    [HttpPost("ack")]
    public async Task<ActionResult> Acknowledge([FromBody] AcknowledgeRequest request, CancellationToken cancellationToken)
    {
        if (!ValidateApiKey())
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        try
        {
            foreach (var messageId in request.MessageIds)
            {
                var targetMessage = await _outboxRepository.GetByIdAsync(messageId, cancellationToken);

                if (targetMessage != null)
                {
                    // Only allow acknowledgment of messages in valid states
                    if (targetMessage.Status != "pending" && targetMessage.Status != "processing" && targetMessage.Status != "failed")
                    {
                        _logger.LogWarning("Skipping acknowledgment for message {MessageId} in invalid state {Status}", messageId, targetMessage.Status);
                        continue;
                    }

                    targetMessage.Status = request.Success ? "completed" : "failed";
                    targetMessage.ProcessedAt = DateTime.UtcNow;
                    if (!request.Success)
                    {
                        targetMessage.LastError = request.Error;
                    }
                    
                    await _outboxRepository.UpdateAsync(targetMessage, cancellationToken);
                }
            }

            return Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while acknowledging outbox messages");
            return StatusCode(500, new { error = "An error occurred while acknowledging messages" });
        }
    }
}

public class AcknowledgeRequest
{
    public List<Guid> MessageIds { get; set; } = new();
    public bool Success { get; set; }
    public string? Error { get; set; }
}
