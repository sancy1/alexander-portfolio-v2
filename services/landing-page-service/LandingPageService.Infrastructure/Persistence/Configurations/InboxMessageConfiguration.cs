// filepath: LandingPageService.Infrastructure/Persistence/Configurations/InboxMessageConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for InboxMessage to landing_page.inbox_messages

using LandingPageService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LandingPageService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the InboxMessage entity to the landing_page.inbox_messages table exactly as
/// created by DDL script 020. Every column is named explicitly; no convention is relied
/// upon. The inbox is a journal: it has no updated_at and no lifecycle flags.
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
        builder.ToTable("inbox_messages", "landing_page");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid");

        builder.Property(e => e.EventId).HasColumnName("event_id").HasColumnType("uuid").IsRequired();
        builder.HasIndex(e => e.EventId).IsUnique().HasDatabaseName("ux_inbox_event_id");

        builder.Property(e => e.EventType).HasColumnName("event_type").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.RoutingKey).HasColumnName("routing_key").HasColumnType("varchar(100)");
        builder.Property(e => e.SourceService).HasColumnName("source_service").HasColumnType("varchar(50)").IsRequired();

        builder.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();

        builder.Property(e => e.ReceivedAt).HasColumnName("received_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(e => e.Processed).HasColumnName("processed").HasColumnType("boolean").IsRequired();
        builder.Property(e => e.ProcessedAt).HasColumnName("processed_at").HasColumnType("timestamptz");
        builder.Property(e => e.RetryCount).HasColumnName("retry_count").HasColumnType("integer").IsRequired();
        builder.Property(e => e.Error).HasColumnName("error").HasColumnType("text");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
    }
}
