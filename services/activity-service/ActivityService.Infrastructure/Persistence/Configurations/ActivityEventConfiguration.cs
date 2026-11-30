// File: ActivityService.Infrastructure/Persistence/Configurations/ActivityEventConfiguration.cs
// Purpose: EF Core mapping for ActivityEvent to activity.activity_events.

using ActivityService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ActivityService.Infrastructure.Persistence.Configurations;

public sealed class ActivityEventConfiguration : IEntityTypeConfiguration<ActivityEvent>
{
    public void Configure(EntityTypeBuilder<ActivityEvent> builder)
    {
        builder.ToTable("activity_events", "activity");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.Category).HasColumnName("category").HasColumnType("varchar(20)").IsRequired();
        builder.Property(e => e.Subtype).HasColumnName("subtype").HasColumnType("varchar(60)").IsRequired();
        builder.Property(e => e.Title).HasColumnName("title").HasColumnType("varchar(300)").IsRequired();
        builder.Property(e => e.Meta).HasColumnName("meta").HasColumnType("varchar(500)");
        builder.Property(e => e.ActorId).HasColumnName("actor_id").HasColumnType("uuid");
        builder.Property(e => e.TargetType).HasColumnName("target_type").HasColumnType("varchar(30)");
        builder.Property(e => e.TargetId).HasColumnName("target_id").HasColumnType("varchar(100)");
        builder.Property(e => e.TargetLabel).HasColumnName("target_label").HasColumnType("varchar(300)");
        builder.Property(e => e.SourceService).HasColumnName("source_service").HasColumnType("varchar(50)").IsRequired();
        builder.Property(e => e.SourceEventId).HasColumnName("source_event_id").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.SourceEventType).HasColumnName("source_event_type").HasColumnType("varchar(150)").IsRequired();
        builder.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();

        // Dedup: one activity row per source event.
        builder.HasIndex(e => new { e.SourceService, e.SourceEventId })
            .IsUnique().HasDatabaseName("ux_activity_source_event");

        // Feed query: user's timeline newest-first.
        builder.HasIndex(e => new { e.UserId, e.CreatedAt })
            .HasDatabaseName("ix_activity_user_time")
            .IsDescending(false, true);

        // Filter query.
        builder.HasIndex(e => new { e.UserId, e.Category, e.CreatedAt })
            .HasDatabaseName("ix_activity_user_cat");
    }
}
