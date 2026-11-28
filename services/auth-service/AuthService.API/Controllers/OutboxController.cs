// File: AuthService.API/Controllers/OutboxController.cs
// Purpose: Endpoints for monitoring and manually processing outbox
// Layer: API

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;
using System.Linq;
using AuthService.Application.Interfaces.Persistence;

namespace AuthService.API.Controllers;

[ApiController]
[Route("api/v1/admin/outbox")]
[Authorize(Roles = "Admin,SuperAdmin")]
public class OutboxController : ControllerBase
{
    private readonly IOutboxRepository _outboxRepository;
    private readonly ILogger<OutboxController> _logger;

    public OutboxController(IOutboxRepository outboxRepository, ILogger<OutboxController> logger)
    {
        _outboxRepository = outboxRepository;
        _logger = logger;
    }

    /// <summary>
    /// Get pending outbox message count
    /// </summary>
    [HttpGet("pending")]
    public async Task<IActionResult> GetPendingCount()
    {
        var count = await _outboxRepository.GetPendingCountAsync();
        return Ok(new { pendingCount = count });
    }

    /// <summary>
    /// List the oldest pending (globally unprocessed) outbox messages
    /// </summary>
    [HttpGet("messages")]
    public async Task<IActionResult> GetPendingMessages([FromQuery] int limit = 20)
    {
        if (limit < 1) limit = 1;
        if (limit > 100) limit = 100;

        var messages = await _outboxRepository.GetUnprocessedMessagesAsync(limit);
        return Ok(new
        {
            count = messages.Count,
            messages = messages.Select(m => new
            {
                m.Id,
                m.EventType,
                m.RoutingKey,
                m.CreatedAt,
                m.ProcessedAt
            })
        });
    }

    /// <summary>
    /// Clean up old processed messages
    /// </summary>
    [HttpDelete("cleanup")]
    public async Task<IActionResult> CleanupOldMessages([FromQuery] int daysToKeep = 7)
    {
        await _outboxRepository.CleanupProcessedMessagesAsync(daysToKeep);
        _logger.LogInformation("Admin triggered outbox cleanup for messages older than {Days} days", daysToKeep);
        return Ok(new { message = $"Cleaned up messages older than {daysToKeep} days" });
    }
}
