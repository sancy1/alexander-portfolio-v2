// File: ActivityService.Infrastructure/Persistence/Configurations/InboxMessageConfiguration.cs
// Purpose: EF Core mapping for InboxMessage to activity.inbox_messages.

using ActivityService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ActivityService.Infrastructure.Persistence.Configurations;

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("inbox_messages", "activity", t =>
        {
            t.HasCheckConstraint("chk_inbox_processed_consistency",
                "(processed = false AND processed_at IS NULL) OR (processed = true AND processed_at IS NOT NULL)");
            t.HasCheckConstraint("chk_inbox_retry_count", "retry_count >= 0");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.EventId).HasColumnName("event_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.EventType).HasColumnName("event_type").HasColumnType("varchar(150)").IsRequired();
        builder.Property(e => e.RoutingKey).HasColumnName("routing_key").HasColumnType("varchar(150)");
        builder.Property(e => e.SourceService).HasColumnName("source_service").HasColumnType("varchar(50)").IsRequired();

        builder.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();

        builder.Property(e => e.ReceivedAt).HasColumnName("received_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(e => e.Processed).HasColumnName("processed").HasColumnType("boolean").IsRequired()
            .HasDefaultValue(false);
        builder.Property(e => e.ProcessedAt).HasColumnName("processed_at").HasColumnType("timestamptz");
        builder.Property(e => e.RetryCount).HasColumnName("retry_count").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.Error).HasColumnName("error").HasColumnType("text");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");

        // Dedup on (source_service, event_id) — same event id can exist across services.
        builder.HasIndex(e => new { e.SourceService, e.EventId })
            .IsUnique().HasDatabaseName("ux_inbox_source_event");

        // Backlog drain path: unprocessed rows oldest-first.
        builder.HasIndex(e => new { e.Processed, e.ReceivedAt })
            .HasDatabaseName("idx_activity_inbox_unprocessed")
            .HasFilter("processed = false");
    }
}
