// filepath: ProjectService.Infrastructure/Persistence/Configurations/InboxMessageConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for InboxMessage to project.inbox_messages

using ProjectService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ProjectService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the InboxMessage entity to the project.inbox_messages table. The inbox is a
/// journal: it has no updated_at and no lifecycle flags. Mirrors the
/// landing_page.inbox_messages contract (DDL script 020) under the blog schema.
/// </summary>
/// <remarks>
/// Discovered automatically by AppDbContext.OnModelCreating through
/// ApplyConfigurationsFromAssembly. Do not register manually.
/// </remarks>
public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("inbox_messages", "record", t =>
        {
            t.HasCheckConstraint("chk_inbox_processed_consistency",
                "(processed = false AND processed_at IS NULL) OR (processed = true AND processed_at IS NOT NULL)");
            t.HasCheckConstraint("chk_inbox_retry_count", "retry_count >= 0");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.EventId).HasColumnName("event_id").HasColumnType("uuid").IsRequired();
        builder.HasIndex(e => e.EventId).IsUnique().HasDatabaseName("ux_inbox_event_id");

        builder.Property(e => e.EventType).HasColumnName("event_type").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.RoutingKey).HasColumnName("routing_key").HasColumnType("varchar(100)");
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

        // Backlog drain path: unprocessed rows oldest-first
        builder.HasIndex(e => new { e.Processed, e.ReceivedAt })
            .HasDatabaseName("idx_record_inbox_unprocessed")
            .HasFilter("processed = false");
    }
}
