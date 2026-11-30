// File: RiskService.IntegrationTests/RiskDecisionServiceTests.cs
// layer:    IntegrationTests
// purpose:  S42/S43 — decision engine + anomaly detection against real Postgres
//           (Testcontainers). Covers allow/deny/throttle paths, suspension
//           override, velocity rules, outbox emission, and incident creation.

using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using RiskService.Application.Interfaces;
using RiskService.Domain.Entities;
using RiskService.Infrastructure.Outbox;
using RiskService.Infrastructure.Persistence;
using RiskService.Infrastructure.Services;
using Testcontainers.PostgreSql;
using Xunit;

namespace RiskService.IntegrationTests;

public sealed class RiskDecisionServiceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine").Build();
    private AppDbContext _db = null!;
    private RiskDecisionService _svc = null!;

    public async Task InitializeAsync()
    {
        await _pg.StartAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_pg.GetConnectionString())
            .Options;
        _db = new AppDbContext(options);
        await _db.Database.MigrateAsync();
        _svc = new RiskDecisionService(_db, new OutboxEmitter(_db, new StubCorrelation(), NullLogger<OutboxEmitter>.Instance),
            NullLogger<RiskDecisionService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _pg.DisposeAsync();
    }

    private static RiskDecisionService.DecisionRequest Req(
        string action = "generate", Guid? actor = null, string service = "ai-studio")
        => new(service, actor, action, null, "127.0.0.1", null, null);

    [Fact]
    public async Task NoRules_NoSuspension_Allows()
    {
        var result = await _svc.EvaluateAsync(Req());
        result.Decision.Should().Be("allow");
        result.RiskScore.Should().Be(0);
        (await _db.RiskDecisions.CountAsync()).Should().Be(1);
        (await _db.OutboxMessages.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task ActiveSuspension_Denies()
    {
        var actor = Guid.NewGuid();
        _db.Suspensions.Add(new Suspension
        {
            ActorId = actor, Reason = "test", StartsAt = DateTime.UtcNow.AddMinutes(-1),
            EndsAt = DateTime.UtcNow.AddHours(1), Lifted = false, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var result = await _svc.EvaluateAsync(Req(actor: actor));
        result.Decision.Should().Be("deny");
        result.ReasonCodes.Should().Contain("active_suspension");
    }

    [Fact]
    public async Task VelocityRule_TriggersThrottle()
    {
        var actor = Guid.NewGuid();
        _db.RiskRules.Add(new RiskRule
        {
            Name = "gen-velocity", Scope = "actor", Action = "generate",
            Threshold = 3, WindowSeconds = 3600, Decision = "throttle", Enabled = true,
            CreatedAt = DateTime.UtcNow
        });
        // Seed 3 prior events inside the window.
        for (var i = 0; i < 3; i++)
        {
            _db.RiskEvents.Add(new RiskEvent
            {
                Service = "ai-studio", ActorId = actor, Action = "generate",
                CreatedAt = DateTime.UtcNow.AddMinutes(-i)
            });
        }
        await _db.SaveChangesAsync();

        var result = await _svc.EvaluateAsync(Req(actor: actor));
        result.Decision.Should().Be("throttle");
        result.ReasonCodes.Should().Contain(r => r.StartsWith("velocity:"));
        result.RetryAfterSeconds.Should().Be(3600);
    }

    [Fact]
    public async Task IngestEvent_StoresAndSurvivesAnomalyCheck()
    {
        var evt = await _svc.IngestEventAsync(
            "blog-service", Guid.NewGuid(), "post.view", null,
            "10.0.0.1", "req-1", JsonDocument.Parse("{\"k\":1}").RootElement, default);

        evt.Id.Should().NotBeEmpty();
        (await _db.RiskEvents.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task ResolveReviewCase_ClosesIncident()
    {
        var incident = new SecurityIncident
        {
            Service = "ai-studio", Action = "generate", Severity = "high",
            Summary = "test", Status = "open", CreatedAt = DateTime.UtcNow
        };
        _db.SecurityIncidents.Add(incident);
        await _db.SaveChangesAsync(); // Id is DB-generated — must save before linking
        var rc = new ReviewCase
        {
            IncidentId = incident.Id, Service = "ai-studio",
            Reason = "test", Status = "open", CreatedAt = DateTime.UtcNow
        };
        _db.ReviewCases.Add(rc);
        await _db.SaveChangesAsync();

        var resolved = await _svc.ResolveReviewCaseAsync(rc.Id, "benign", default);
        resolved.Should().NotBeNull();
        resolved!.Status.Should().Be("resolved");
        (await _db.SecurityIncidents.FirstAsync(i => i.Id == incident.Id)).Status.Should().Be("resolved");
    }

    private sealed class StubCorrelation : ICorrelationContext
    {
        public string? CurrentId => null;
    }
}
