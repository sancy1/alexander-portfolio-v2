// filepath: ProjectService.Infrastructure/Persistence/Configurations/OutboxMessageConsumerConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for OutboxMessageConsumer to blog.outbox_message_consumers

using ProjectService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ProjectService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the OutboxMessageConsumer entity to the blog.outbox_message_consumers table.
/// </summary>
public sealed class OutboxMessageConsumerConfiguration : IEntityTypeConfiguration<OutboxMessageConsumer>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<OutboxMessageConsumer> builder)
    {
        builder.ToTable("outbox_message_consumers", "record");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.OutboxMessageId).HasColumnName("outbox_message_id").HasColumnType("uuid").IsRequired();
        builder.HasIndex(e => e.OutboxMessageId).HasDatabaseName("idx_outbox_consumers_message_id");

        builder.Property(e => e.ConsumerId).HasColumnName("consumer_id").HasColumnType("varchar(100)").IsRequired();
        builder.HasIndex(e => e.ConsumerId).HasDatabaseName("idx_outbox_consumers_consumer_id");

        builder.Property(e => e.ProcessedAt).HasColumnName("processed_at").HasColumnType("timestamptz");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");

        // Unique constraint on (outbox_message_id, consumer_id)
        builder.HasIndex(e => new { e.OutboxMessageId, e.ConsumerId })
            .IsUnique()
            .HasDatabaseName("ux_outbox_consumers_message_consumer");

        // Foreign key relationship
        builder.HasOne(e => e.OutboxMessage)
            .WithMany()
            .HasForeignKey(e => e.OutboxMessageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
