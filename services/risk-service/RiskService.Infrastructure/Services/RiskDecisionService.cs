// File: RiskService.Infrastructure/Services/RiskDecisionService.cs
// layer:    Infrastructure / Services
// purpose:  Rule evaluation + decision persistence for POST /api/v1/risk/decisions (S06).
//           Velocity rules count recent risk_events per actor+action within window;
//           active suspensions force deny. Every decision is persisted and emitted
//           to the outbox as risk.decision.made.

using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RiskService.Application.Interfaces.Messaging;
using RiskService.Domain.Entities;
using RiskService.Infrastructure.Persistence;
using RiskService.Infrastructure.Resilience;

namespace RiskService.Infrastructure.Services;

public sealed class RiskDecisionService
{
    private readonly AppDbContext _db;
    private readonly IOutboxEmitter _outbox;
    private readonly ILogger<RiskDecisionService> _logger;

    public RiskDecisionService(AppDbContext db, IOutboxEmitter outbox, ILogger<RiskDecisionService> logger)
    {
        _db = db;
        _outbox = outbox;
        _logger = logger;
    }

    public sealed record DecisionRequest(
        string Service, Guid? ActorId, string Action, string? ResourceId,
        string? IpAddress, string? RequestId, JsonElement? Signals);

    public sealed record DecisionResult(
        Guid DecisionId, string Decision, int RiskScore,
        IReadOnlyList<string> ReasonCodes, string PolicyVersion,
        int? RetryAfterSeconds);

    public async Task<DecisionResult> EvaluateAsync(DecisionRequest req, CancellationToken ct = default)
    {
        var reasons = new List<string>();
        var score = 0;

        // 1. Active suspension -> deny
        var suspended = await _db.Suspensions.AsNoTracking().AnyAsync(s =>
            !s.Lifted &&
            (s.ActorId == req.ActorId || (req.ActorId == null && s.Service == req.Service)) &&
            s.StartsAt <= DateTime.UtcNow &&
            (s.EndsAt == null || s.EndsAt > DateTime.UtcNow), ct);
        if (suspended)
        {
            reasons.Add("active_suspension");
            score += 100;
        }

        // 2. Velocity rules: count recent events for actor+action within window
        var rules = await _db.RiskRules.AsNoTracking()
            .Where(r => r.Enabled && r.Action == req.Action)
            .ToListAsync(ct);

        string decision = "allow";
        int? retryAfter = null;

        foreach (var rule in rules)
        {
            var windowStart = DateTime.UtcNow.AddSeconds(-rule.WindowSeconds);
            var count = await _db.RiskEvents.AsNoTracking()
                .CountAsync(e => e.Action == req.Action
                              && e.ActorId == req.ActorId
                              && e.CreatedAt >= windowStart, ct);
            if (count >= rule.Threshold)
            {
                reasons.Add($"velocity:{rule.Name}");
                score += 40;
                decision = rule.Decision; // last matching rule wins (ordered later)
                retryAfter = rule.WindowSeconds;
            }
        }

        // 3. Escalate score-only signals
        if (score >= 80 && decision == "allow") decision = "deny";
        else if (score >= 40 && decision == "allow") decision = "throttle";

        var record = new RiskDecision
        {
            Service = req.Service,
            ActorId = req.ActorId,
            Action = req.Action,
            ResourceId = req.ResourceId,
            Decision = decision,
            RiskScore = Math.Min(score, 100),
            ReasonCodesJson = JsonSerializer.Serialize(reasons),
            PolicyVersion = "v1",
            RetryAfterSeconds = retryAfter,
            CreatedAt = DateTime.UtcNow
        };

        await _db.Database.ExecuteInResilientTransactionAsync(async () =>
        {
            _db.RiskDecisions.Add(record);
            await _db.SaveChangesAsync(ct);
            await _outbox.EmitAsync(
                req.ActorId ?? Guid.Empty, "service", "risk.decision.made", "risk.decision.made",
                new
                {
                    decisionId = record.Id,
                    service = req.Service,
                    actorId = req.ActorId,
                    action = req.Action,
                    decision = record.Decision,
                    riskScore = record.RiskScore,
                    reasonCodes = reasons,
                    policyVersion = record.PolicyVersion
                },
                ct: ct);
            await _db.SaveChangesAsync(ct);
        }, ct);

        _logger.LogInformation(
            "Risk decision {Decision} for {Service}/{Action} actor {ActorId} score {Score}",
            decision, req.Service, req.Action, req.ActorId, record.RiskScore);

        return new DecisionResult(
            record.Id, decision, record.RiskScore, reasons, "v1", retryAfter);
    }

    public async Task<RiskEvent> IngestEventAsync(
        string service, Guid? actorId, string action, string? resourceId,
        string? ipAddress, string? requestId, JsonElement? signals, CancellationToken ct = default)
    {
        var evt = new RiskEvent
        {
            Service = service,
            ActorId = actorId,
            Action = action,
            ResourceId = resourceId,
            IpAddress = ipAddress,
            RequestId = requestId,
            SignalsJson = signals?.GetRawText(),
            CreatedAt = DateTime.UtcNow
        };
        _db.RiskEvents.Add(evt);
        await _db.SaveChangesAsync(ct);
        return evt;
    }
}
