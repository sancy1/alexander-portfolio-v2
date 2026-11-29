// File: RiskService.Infrastructure/Persistence/Configurations/RiskEntitiesConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mappings for risk stub entities (S03 skeleton).

using RiskService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace RiskService.Infrastructure.Persistence.Configurations;

public sealed class RiskEventConfiguration : IEntityTypeConfiguration<RiskEvent>
{
    public void Configure(EntityTypeBuilder<RiskEvent> builder)
    {
        builder.ToTable("risk_events", "risk");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.Service).HasColumnName("service").HasColumnType("varchar(50)").IsRequired();
        builder.Property(e => e.ActorId).HasColumnName("actor_id").HasColumnType("uuid");
        builder.Property(e => e.Action).HasColumnName("action").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.ResourceId).HasColumnName("resource_id").HasColumnType("varchar(200)");
        builder.Property(e => e.IpAddress).HasColumnName("ip_address").HasColumnType("varchar(45)");
        builder.Property(e => e.RequestId).HasColumnName("request_id").HasColumnType("varchar(100)");
        builder.Property(e => e.SignalsJson).HasColumnName("signals_json").HasColumnType("jsonb");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.HasIndex(e => new { e.Service, e.CreatedAt }).HasDatabaseName("ix_risk_events_service_created");
        builder.HasIndex(e => e.ActorId).HasDatabaseName("ix_risk_events_actor");
    }
}

public sealed class RiskDecisionConfiguration : IEntityTypeConfiguration<RiskDecision>
{
    public void Configure(EntityTypeBuilder<RiskDecision> builder)
    {
        builder.ToTable("risk_decisions", "risk", t =>
        {
            t.HasCheckConstraint("chk_risk_decisions_decision",
                "decision IN ('allow','throttle','challenge','quarantine','deny')");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.Service).HasColumnName("service").HasColumnType("varchar(50)").IsRequired();
        builder.Property(e => e.ActorId).HasColumnName("actor_id").HasColumnType("uuid");
        builder.Property(e => e.Action).HasColumnName("action").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.ResourceId).HasColumnName("resource_id").HasColumnType("varchar(200)");
        builder.Property(e => e.Decision).HasColumnName("decision").HasColumnType("varchar(20)").IsRequired();
        builder.Property(e => e.RiskScore).HasColumnName("risk_score").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.ReasonCodesJson).HasColumnName("reason_codes_json").HasColumnType("jsonb");
        builder.Property(e => e.PolicyVersion).HasColumnName("policy_version").HasColumnType("varchar(20)");
        builder.Property(e => e.RetryAfterSeconds).HasColumnName("retry_after_seconds").HasColumnType("integer");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.HasIndex(e => new { e.Service, e.CreatedAt }).HasDatabaseName("ix_risk_decisions_service_created");
        builder.HasIndex(e => e.ActorId).HasDatabaseName("ix_risk_decisions_actor");
    }
}

public sealed class RiskRuleConfiguration : IEntityTypeConfiguration<RiskRule>
{
    public void Configure(EntityTypeBuilder<RiskRule> builder)
    {
        builder.ToTable("risk_rules", "risk");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.Scope).HasColumnName("scope").HasColumnType("varchar(50)").IsRequired();
        builder.Property(e => e.Action).HasColumnName("action").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.Threshold).HasColumnName("threshold").HasColumnType("integer").IsRequired();
        builder.Property(e => e.WindowSeconds).HasColumnName("window_seconds").HasColumnType("integer").IsRequired();
        builder.Property(e => e.Decision).HasColumnName("decision").HasColumnType("varchar(20)").IsRequired();
        builder.Property(e => e.Enabled).HasColumnName("enabled").HasColumnType("boolean").IsRequired()
            .HasDefaultValue(true);
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");
    }
}

public sealed class SuspensionConfiguration : IEntityTypeConfiguration<Suspension>
{
    public void Configure(EntityTypeBuilder<Suspension> builder)
    {
        builder.ToTable("suspensions", "risk");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.ActorId).HasColumnName("actor_id").HasColumnType("uuid");
        builder.Property(e => e.Service).HasColumnName("service").HasColumnType("varchar(50)");
        builder.Property(e => e.Reason).HasColumnName("reason").HasColumnType("text").IsRequired();
        builder.Property(e => e.StartsAt).HasColumnName("starts_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(e => e.EndsAt).HasColumnName("ends_at").HasColumnType("timestamptz");
        builder.Property(e => e.Lifted).HasColumnName("lifted").HasColumnType("boolean").IsRequired()
            .HasDefaultValue(false);
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.HasIndex(e => e.ActorId).HasDatabaseName("ix_suspensions_actor");
    }
}

public sealed class SecurityIncidentConfiguration : IEntityTypeConfiguration<SecurityIncident>
{
    public void Configure(EntityTypeBuilder<SecurityIncident> builder)
    {
        builder.ToTable("security_incidents", "risk");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.Service).HasColumnName("service").HasColumnType("varchar(50)").IsRequired();
        builder.Property(e => e.Action).HasColumnName("action").HasColumnType("varchar(100)");
        builder.Property(e => e.Severity).HasColumnName("severity").HasColumnType("varchar(20)").IsRequired();
        builder.Property(e => e.Summary).HasColumnName("summary").HasColumnType("varchar(500)").IsRequired();
        builder.Property(e => e.DetailsJson).HasColumnName("details_json").HasColumnType("jsonb");
        builder.Property(e => e.Status).HasColumnName("status").HasColumnType("varchar(20)").IsRequired();
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.Property(e => e.ResolvedAt).HasColumnName("resolved_at").HasColumnType("timestamptz");
        builder.HasIndex(e => new { e.Status, e.CreatedAt }).HasDatabaseName("ix_security_incidents_status");
    }
}

public sealed class ReviewCaseConfiguration : IEntityTypeConfiguration<ReviewCase>
{
    public void Configure(EntityTypeBuilder<ReviewCase> builder)
    {
        builder.ToTable("review_cases", "risk");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.IncidentId).HasColumnName("incident_id").HasColumnType("uuid");
        builder.Property(e => e.ActorId).HasColumnName("actor_id").HasColumnType("uuid");
        builder.Property(e => e.Service).HasColumnName("service").HasColumnType("varchar(50)");
        builder.Property(e => e.Reason).HasColumnName("reason").HasColumnType("varchar(500)").IsRequired();
        builder.Property(e => e.Status).HasColumnName("status").HasColumnType("varchar(20)").IsRequired();
        builder.Property(e => e.Resolution).HasColumnName("resolution").HasColumnType("varchar(500)");
        builder.Property(e => e.AssignedTo).HasColumnName("assigned_to").HasColumnType("uuid");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");
        builder.HasIndex(e => e.Status).HasDatabaseName("ix_review_cases_status");
    }
}
