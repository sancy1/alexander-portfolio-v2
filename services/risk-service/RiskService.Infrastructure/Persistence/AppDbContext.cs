// filepath: RiskService.Infrastructure/Persistence/AppDbContext.cs
// Purpose: DbContext for risk-service. Schema-isolated to "risk" (platform decision D1).

using System.Reflection;
using Microsoft.EntityFrameworkCore;
using RiskService.Domain.Entities;

namespace RiskService.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Outbox entities (contract mirror of risk.outbox_*)
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<OutboxMessageConsumer> OutboxMessageConsumers => Set<OutboxMessageConsumer>();

    // Risk domain stubs (S03 skeleton � full schema lands in S06)
    public DbSet<RiskEvent> RiskEvents => Set<RiskEvent>();
    public DbSet<RiskDecision> RiskDecisions => Set<RiskDecision>();
    public DbSet<RiskRule> RiskRules => Set<RiskRule>();
    public DbSet<Suspension> Suspensions => Set<Suspension>();
    public DbSet<SecurityIncident> SecurityIncidents => Set<SecurityIncident>();
    public DbSet<ReviewCase> ReviewCases => Set<ReviewCase>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("risk");
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
