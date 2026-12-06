using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Domain.Entities;

namespace SearchService.API.Controllers;

[ApiController]
[Route("api/v1/index")]
[EnableRateLimiting("api")]
public class IndexController : ControllerBase
{
    private static readonly HashSet<string> AllowedOperations = new(StringComparer.OrdinalIgnoreCase)
    {
        "create", "update", "delete"
    };

    private static readonly HashSet<string> AllowedEntityTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "project", "post", "skill", "experience", "certification", "page", "content-section", "site-config"
    };

    private readonly ISearchIndexOutboxRepository _outboxRepository;
    private readonly ILogger<IndexController> _logger;

    public IndexController(ISearchIndexOutboxRepository outboxRepository, ILogger<IndexController> logger)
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
            _logger.LogError("No inter-service API key is configured. All index requests will be rejected.");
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

    [HttpPost("events")]
    public async Task<ActionResult> IngestEvent([FromBody] IndexEventRequest request, CancellationToken cancellationToken)
    {
        if (!ValidateApiKey())
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }

        if (string.IsNullOrWhiteSpace(request.EntityType) || request.EntityType.Length > 50)
        {
            return BadRequest(new { error = "entityType is required and must be at most 50 characters" });
        }

        if (!AllowedEntityTypes.Contains(request.EntityType))
        {
            return BadRequest(new { error = $"entityType must be one of: {string.Join(", ", AllowedEntityTypes)}" });
        }

        if (!request.EntityId.HasValue || request.EntityId.Value == Guid.Empty)
        {
            return BadRequest(new { error = "entityId is required" });
        }

        if (string.IsNullOrWhiteSpace(request.Operation) || !AllowedOperations.Contains(request.Operation))
        {
            return BadRequest(new { error = "operation must be one of: create, update, delete" });
        }

        string? payload = null;
        if (request.Payload.HasValue)
        {
            payload = request.Payload.Value.ValueKind == JsonValueKind.String
                ? request.Payload.Value.GetString()
                : request.Payload.Value.GetRawText();
        }

        if (request.Operation.Equals("delete", StringComparison.OrdinalIgnoreCase) == false && string.IsNullOrWhiteSpace(payload))
        {
            return BadRequest(new { error = "payload is required for create/update operations" });
        }

        try
        {
            var outbox = new SearchIndexOutbox
            {
                EntityType = request.EntityType,
                EntityId = request.EntityId.Value,
                Operation = request.Operation.ToLowerInvariant(),
                PayloadVersion = request.PayloadVersion > 0 ? request.PayloadVersion : 1,
                Payload = payload,
                Status = "pending"
            };

            await _outboxRepository.AddAsync(outbox, cancellationToken);

            _logger.LogInformation(
                "Index event queued: {Operation} {EntityType}/{EntityId} (outbox {OutboxId})",
                outbox.Operation, outbox.EntityType, outbox.EntityId, outbox.Id);

            return Accepted(new { id = outbox.Id, status = outbox.Status });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while ingesting index event");
            return StatusCode(500, new { error = "An error occurred while ingesting the index event" });
        }
    }
}

public class IndexEventRequest
{
    public string? EntityType { get; set; }
    public Guid? EntityId { get; set; }
    public string? Operation { get; set; }
    public int PayloadVersion { get; set; } = 1;
    public JsonElement? Payload { get; set; }
}
