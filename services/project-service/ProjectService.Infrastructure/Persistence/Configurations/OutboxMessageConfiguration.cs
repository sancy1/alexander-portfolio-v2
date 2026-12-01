// filepath: ProjectService.Infrastructure/Persistence/Configurations/OutboxMessageConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for OutboxMessage to project.outbox_messages
//           Full parity with live landing_page.outbox_messages contract:
//           8 CHECK constraints, 7 performance indexes, DB defaults.
//           updated_at trigger added via raw SQL in the migration.

using ProjectService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ProjectService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the OutboxMessage entity to the project.outbox_messages table. Mirrors the
/// live landing_page.outbox_messages contract verified in DB_INSPECTION.md:
/// same columns, CHECK constraints (source_service = 'project-service'), partial
/// indexes for the pending/retry/failed poll paths, and DB-level defaults.
/// </summary>
/// <remarks>
/// Discovered automatically by AppDbContext.OnModelCreating through
/// ApplyConfigurationsFromAssembly. Do not register manually.
/// </remarks>
public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages", "record", t =>
        {
            t.HasCheckConstraint("chk_outbox_broker", "broker = 'api'");
            t.HasCheckConstraint("chk_outbox_delivery_guarantee",
                "delivery_guarantee IN ('at_least_once','at_most_once','exactly_once')");
            t.HasCheckConstraint("chk_outbox_max_retries", "max_retries >= 0");
            t.HasCheckConstraint("chk_outbox_payload_size",
                "payload_size_bytes IS NULL OR payload_size_bytes >= 0");
            t.HasCheckConstraint("chk_outbox_processed_consistency",
                "(is_processed = false AND processed_at IS NULL) OR (is_processed = true AND processed_at IS NOT NULL)");
            t.HasCheckConstraint("chk_outbox_retry_ceiling", "retry_count <= max_retries + 5");
            t.HasCheckConstraint("chk_outbox_retry_count", "retry_count >= 0");
            t.HasCheckConstraint("chk_outbox_source_service", "source_service = 'project-service'");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.EventId).HasColumnName("event_id").HasColumnType("uuid").IsRequired();
        builder.HasIndex(e => e.EventId).IsUnique().HasDatabaseName("ux_outbox_event_id");

        builder.Property(e => e.EventType).HasColumnName("event_type").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.RoutingKey).HasColumnName("routing_key").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.Broker).HasColumnName("broker").HasColumnType("varchar(50)").IsRequired()
            .HasDefaultValue("api");
        builder.Property(e => e.SourceService).HasColumnName("source_service").HasColumnType("varchar(50)").IsRequired()
            .HasDefaultValue("project-service");

        builder.Property(e => e.CorrelationId).HasColumnName("correlation_id").HasColumnType("uuid");
        builder.Property(e => e.CausationId).HasColumnName("causation_id").HasColumnType("uuid");

        builder.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(e => e.PayloadSizeBytes).HasColumnName("payload_size_bytes").HasColumnType("bigint");

        builder.Property(e => e.IsProcessed).HasColumnName("is_processed").HasColumnType("boolean").IsRequired()
            .HasDefaultValue(false);
        builder.Property(e => e.ProcessedAt).HasColumnName("processed_at").HasColumnType("timestamptz");
        builder.Property(e => e.PublishedAt).HasColumnName("published_at").HasColumnType("timestamptz");

        builder.Property(e => e.RetryCount).HasColumnName("retry_count").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.MaxRetries).HasColumnName("max_retries").HasColumnType("integer").IsRequired()
            .HasDefaultValue(5);
        builder.Property(e => e.NextRetryAt).HasColumnName("next_retry_at").HasColumnType("timestamptz");

        builder.Property(e => e.LastError).HasColumnName("last_error").HasColumnType("text");
        builder.Property(e => e.ErrorDetails).HasColumnName("error_details").HasColumnType("jsonb");
        builder.Property(e => e.Headers).HasColumnName("headers").HasColumnType("jsonb").IsRequired()
            .HasDefaultValueSql("'{}'::jsonb");

        builder.Property(e => e.DeliveryGuarantee).HasColumnName("delivery_guarantee").HasColumnType("varchar(20)").IsRequired()
            .HasDefaultValue("at_least_once");
        builder.Property(e => e.Version).HasColumnName("version").HasColumnType("integer").IsRequired()
            .HasDefaultValue(1);

        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");

        // ---- Performance indexes (mirror landing_page, blog-prefixed names) ----

        // Pending poll path: GET /api/v1/outbox/pending filters !is_processed ORDER BY created_at
        builder.HasIndex(e => e.CreatedAt)
            .HasDatabaseName("idx_record_outbox_pending")
            .HasFilter("is_processed = false");

        // Retry sweeper path
        builder.HasIndex(e => new { e.NextRetryAt, e.CreatedAt })
            .HasDatabaseName("idx_record_outbox_retry")
            .HasFilter("is_processed = false AND next_retry_at IS NOT NULL");

        // Failed/escalation path
        builder.HasIndex(e => new { e.RetryCount, e.CreatedAt })
            .HasDatabaseName("idx_record_outbox_failed")
            .HasFilter("is_processed = false AND retry_count > max_retries");

        // NOTE: idx_record_outbox_created (created_at DESC, unfiltered) cannot be expressed
        // here — EF merges indexes on the same property set. It is added via raw SQL in
        // the InitialOutbox migration, mirroring how landing_page gained its indexes.

        builder.HasIndex(e => new { e.EventType, e.CreatedAt })
            .IsDescending(false, true)
            .HasDatabaseName("idx_record_outbox_event_type");

        // Tracing lookups
        builder.HasIndex(e => e.CorrelationId)
            .HasDatabaseName("idx_record_outbox_correlation")
            .HasFilter("correlation_id IS NOT NULL");

        builder.HasIndex(e => e.CausationId)
            .HasDatabaseName("idx_record_outbox_causation")
            .HasFilter("causation_id IS NOT NULL");
    }
}
