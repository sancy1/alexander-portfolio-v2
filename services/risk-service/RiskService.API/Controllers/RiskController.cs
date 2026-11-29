// File: RiskService.API/Controllers/RiskController.cs
// layer:    API / Controllers
// purpose:  Internal risk API (S06): synchronous decisions + async event ingestion.
//           Auth: X-Api-Key only (service-to-service; no JWT by design).

using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using RiskService.Infrastructure.Services;

namespace RiskService.API.Controllers;

public sealed class DecisionRequestDto
{
    public string Service { get; set; } = string.Empty;
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? ResourceId { get; set; }
    public string? IpAddress { get; set; }
    public string? RequestId { get; set; }
    public JsonElement? Signals { get; set; }
}

public sealed class RiskEventRequestDto
{
    public string Service { get; set; } = string.Empty;
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? ResourceId { get; set; }
    public string? IpAddress { get; set; }
    public string? RequestId { get; set; }
    public JsonElement? Signals { get; set; }
}

/// <summary>
/// Risk decision + event ingestion endpoints. Internal only — callers are
/// other services (blog, ai-studio, auth) presenting X-Api-Key.
/// </summary>
[ApiController]
[Route("api/v1/risk")]
[Produces("application/json")]
public sealed class RiskController : ControllerBase
{
    private readonly RiskDecisionService _risk;
    private readonly IConfiguration _configuration;
    private readonly ILogger<RiskController> _logger;

    public RiskController(RiskDecisionService risk, IConfiguration configuration, ILogger<RiskController> logger)
    {
        _risk = risk;
        _configuration = configuration;
        _logger = logger;
    }

    private bool AuthenticateCaller()
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var extracted)) return false;
        var legacyKey = Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY")
            ?? _configuration["InterService:ApiKey"];
        if (string.IsNullOrWhiteSpace(legacyKey)) return false;
        return InterServiceAuth.TryAuthenticate(extracted.ToString(), legacyKey, out _);
    }

    /// <summary>
    /// POST /api/v1/risk/decisions — synchronous allow/throttle/challenge/quarantine/deny.
    /// Budget: p99 &lt; 50ms; on internal error callers MUST fail closed (deny).
    /// </summary>
    [HttpPost("decisions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Decide([FromBody] DecisionRequestDto body, CancellationToken ct)
    {
        if (!AuthenticateCaller())
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }
        if (string.IsNullOrWhiteSpace(body.Service) || string.IsNullOrWhiteSpace(body.Action))
        {
            return BadRequest(new { error = "service and action are required" });
        }

        try
        {
            var result = await _risk.EvaluateAsync(new RiskDecisionService.DecisionRequest(
                body.Service, body.ActorId, body.Action, body.ResourceId,
                body.IpAddress, body.RequestId, body.Signals), ct);

            return Ok(new
            {
                decisionId = result.DecisionId,
                decision = result.Decision,
                riskScore = result.RiskScore,
                reasonCodes = result.ReasonCodes,
                policyVersion = result.PolicyVersion,
                retryAfterSeconds = result.RetryAfterSeconds
            });
        }
        catch (Exception ex)
        {
            // Fail closed: callers treat 5xx as deny per contract.
            _logger.LogError(ex, "Risk evaluation failed for {Service}/{Action}", body.Service, body.Action);
            return StatusCode(500, new { error = "risk evaluation unavailable" });
        }
    }

    /// <summary>
    /// POST /api/v1/risk/events — async signal ingestion (fire-and-forget for callers).
    /// </summary>
    [HttpPost("events")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Ingest([FromBody] RiskEventRequestDto body, CancellationToken ct)
    {
        if (!AuthenticateCaller())
        {
            return Unauthorized(new { error = "Invalid or missing API key" });
        }
        if (string.IsNullOrWhiteSpace(body.Service) || string.IsNullOrWhiteSpace(body.Action))
        {
            return BadRequest(new { error = "service and action are required" });
        }

        var evt = await _risk.IngestEventAsync(
            body.Service, body.ActorId, body.Action, body.ResourceId,
            body.IpAddress, body.RequestId, body.Signals, ct);

        return Accepted(new { eventId = evt.Id });
    }
}
