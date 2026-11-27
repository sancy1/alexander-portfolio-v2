// filepath: LandingPageService.Infrastructure/Persistence/Configurations/OutboxMessageConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for OutboxMessage to landing_page.outbox_messages

using LandingPageService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LandingPageService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the OutboxMessage entity to the landing_page.outbox_messages table exactly as
/// created by DDL script 021. Every column is named explicitly; no convention is relied
/// upon. Every DateTime property maps to timestamptz, not the Npgsql default.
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
        builder.ToTable("outbox_messages", "landing_page");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid");

        builder.Property(e => e.EventId).HasColumnName("event_id").HasColumnType("uuid").IsRequired();
        builder.HasIndex(e => e.EventId).IsUnique().HasDatabaseName("ux_outbox_event_id");

        builder.Property(e => e.EventType).HasColumnName("event_type").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.RoutingKey).HasColumnName("routing_key").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.Broker).HasColumnName("broker").HasColumnType("varchar(50)").IsRequired();
        builder.Property(e => e.SourceService).HasColumnName("source_service").HasColumnType("varchar(50)").IsRequired();

        builder.Property(e => e.CorrelationId).HasColumnName("correlation_id").HasColumnType("uuid");
        builder.Property(e => e.CausationId).HasColumnName("causation_id").HasColumnType("uuid");

        builder.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(e => e.PayloadSizeBytes).HasColumnName("payload_size_bytes").HasColumnType("integer");

        builder.Property(e => e.IsProcessed).HasColumnName("is_processed").HasColumnType("boolean").IsRequired();
        builder.Property(e => e.ProcessedAt).HasColumnName("processed_at").HasColumnType("timestamptz");
        builder.Property(e => e.PublishedAt).HasColumnName("published_at").HasColumnType("timestamptz");

        builder.Property(e => e.RetryCount).HasColumnName("retry_count").HasColumnType("integer").IsRequired();
        builder.Property(e => e.MaxRetries).HasColumnName("max_retries").HasColumnType("integer").IsRequired();
        builder.Property(e => e.NextRetryAt).HasColumnName("next_retry_at").HasColumnType("timestamptz");

        builder.Property(e => e.LastError).HasColumnName("last_error").HasColumnType("text");
        builder.Property(e => e.ErrorDetails).HasColumnName("error_details").HasColumnType("jsonb");
        builder.Property(e => e.Headers).HasColumnName("headers").HasColumnType("jsonb").IsRequired();

        builder.Property(e => e.DeliveryGuarantee).HasColumnName("delivery_guarantee").HasColumnType("varchar(20)").IsRequired();
        builder.Property(e => e.Version).HasColumnName("version").HasColumnType("integer").IsRequired();

        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
    }
}
