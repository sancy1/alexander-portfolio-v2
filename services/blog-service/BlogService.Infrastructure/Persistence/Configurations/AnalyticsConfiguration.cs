// File: BlogService.Infrastructure/Persistence/Configurations/AnalyticsConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for analytics_events + post_stats_daily (S42).

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class AnalyticsEventConfiguration : IEntityTypeConfiguration<AnalyticsEvent>
{
    public void Configure(EntityTypeBuilder<AnalyticsEvent> builder)
    {
        builder.ToTable("analytics_events", "blog");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.PostId).HasColumnName("post_id");
        builder.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(30).IsRequired();
        builder.Property(x => x.ActorId).HasColumnName("actor_id");
        builder.Property(x => x.Referrer).HasColumnName("referrer").HasMaxLength(500);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(x => new { x.PostId, x.EventType, x.CreatedAt })
            .HasDatabaseName("ix_analytics_events_post_type_time");
        builder.HasIndex(x => x.CreatedAt).HasDatabaseName("ix_analytics_events_time");
    }
}

public sealed class PostStatsDailyConfiguration : IEntityTypeConfiguration<PostStatsDaily>
{
    public void Configure(EntityTypeBuilder<PostStatsDaily> builder)
    {
        builder.ToTable("post_stats_daily", "blog");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.PostId).HasColumnName("post_id");
        builder.Property(x => x.Date).HasColumnName("date");
        builder.Property(x => x.Views).HasColumnName("views");
        builder.Property(x => x.Likes).HasColumnName("likes");
        builder.Property(x => x.Comments).HasColumnName("comments");
        builder.Property(x => x.Shares).HasColumnName("shares");
        builder.Property(x => x.Bookmarks).HasColumnName("bookmarks");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.PostId, x.Date })
            .IsUnique()
            .HasDatabaseName("ux_post_stats_daily_post_date");
    }
}
