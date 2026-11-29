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
        await DetectAnomalyAsync(service, action, ct);
        return evt;
    }

    /// <summary>
    /// S42 anomaly detection: compare the last hour's event volume for
    /// service+action against the trailing 7-day hourly baseline. When the
    /// current hour exceeds 3x baseline (and an absolute floor), raise a
    /// SecurityIncident + ReviewCase — deduped while one is already open.
    /// </summary>
    private async Task DetectAnomalyAsync(string service, string action, CancellationToken ct)
    {
        try
        {
            var now = DateTime.UtcNow;
            var hourAgo = now.AddHours(-1);
            var weekAgo = now.AddDays(-7);

            var current = await _db.RiskEvents.AsNoTracking()
                .CountAsync(e => e.Service == service && e.Action == action
                              && e.CreatedAt >= hourAgo, ct);
            var baseline = await _db.RiskEvents.AsNoTracking()
                .Where(e => e.Service == service && e.Action == action
                         && e.CreatedAt >= weekAgo && e.CreatedAt < hourAgo)
                .GroupBy(_ => 1)
                .Select(g => (long?)g.Count() / 167.0) // avg per hour over ~7 days
                .FirstOrDefaultAsync(ct) ?? 0;

            const long floor = 50;
            if (current < floor || current <= baseline * 3) return;

            var alreadyOpen = await _db.SecurityIncidents.AnyAsync(i =>
                i.Service == service && i.Action == action
                && i.Status == "open", ct);
            if (alreadyOpen) return;

            var incident = new SecurityIncident
            {
                Id = Guid.NewGuid(),
                Service = service,
                Action = action,
                Severity = current > baseline * 10 ? "high" : "medium",
                Summary = $"Anomalous event volume: {current} events in the last hour " +
                          $"vs baseline {baseline:F1}/hr for {service}/{action}",
                DetailsJson = JsonSerializer.Serialize(new
                {
                    currentHourCount = current,
                    baselinePerHour = Math.Round(baseline, 2),
                    windowStart = hourAgo,
                }),
                Status = "open",
                CreatedAt = now,
            };
            _db.SecurityIncidents.Add(incident);
            _db.ReviewCases.Add(new ReviewCase
            {
                IncidentId = incident.Id,
                Service = service,
                Reason = $"auto-anomaly: {service}/{action} volume spike",
                Status = "open",
                CreatedAt = now,
            });
            await _db.SaveChangesAsync(ct);
            _logger.LogWarning(
                "Security incident opened for {Service}/{Action}: {Count} events/hr vs baseline {Baseline:F1}",
                service, action, current, baseline);
        }
        catch (Exception ex)
        {
            // Anomaly detection must never break ingestion.
            _logger.LogError(ex, "Anomaly detection failed for {Service}/{Action}", service, action);
        }
    }
    // ---------- S42 admin queries ----------

    public IQueryable<SecurityIncident> IncidentsQuery(string? status, int take)
    {
        var q = _db.SecurityIncidents.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(i => i.Status == status);
        return q.OrderByDescending(i => i.CreatedAt).Take(take);
    }

    public IQueryable<ReviewCase> ReviewCasesQuery(string? status, int take)
    {
        var q = _db.ReviewCases.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(r => r.Status == status);
        return q.OrderByDescending(r => r.CreatedAt).Take(take);
    }

    public async Task<ReviewCase?> ResolveReviewCaseAsync(Guid id, string resolution, CancellationToken ct)
    {
        var rc = await _db.ReviewCases.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rc is null) return null;
        rc.Status = "resolved";
        rc.Resolution = resolution;
        rc.UpdatedAt = DateTime.UtcNow;
        if (rc.IncidentId is not null)
        {
            var inc = await _db.SecurityIncidents.FirstOrDefaultAsync(i => i.Id == rc.IncidentId, ct);
            if (inc is not null) { inc.Status = "resolved"; inc.ResolvedAt = DateTime.UtcNow; }
        }
        await _db.SaveChangesAsync(ct);
        return rc;
    }
}
