// filepath: LandingPageService.Infrastructure/Persistence/Configurations/AnalyticsEventConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core configuration for AnalyticsEvent entity

using LandingPageService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LandingPageService.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for AnalyticsEvent entity.
/// </summary>
public sealed class AnalyticsEventConfiguration : IEntityTypeConfiguration<AnalyticsEvent>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AnalyticsEvent> builder)
    {
        builder.ToTable("analytics_events");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.EventType)
            .HasColumnName("event_type")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.PagePath)
            .HasColumnName("page_path")
            .HasMaxLength(500);

        builder.Property(e => e.ContentSection)
            .HasColumnName("content_section")
            .HasMaxLength(50);

        builder.Property(e => e.SessionId)
            .HasColumnName("session_id")
            .HasMaxLength(100);

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.UserType)
            .HasColumnName("user_type")
            .HasMaxLength(20);

        builder.Property(e => e.IpAddress)
            .HasColumnName("ip_address")
            .HasMaxLength(45);

        builder.Property(e => e.UserAgent)
            .HasColumnName("user_agent")
            .HasMaxLength(500);

        builder.Property(e => e.Referrer)
            .HasColumnName("referrer")
            .HasMaxLength(1000);

        builder.Property(e => e.Metadata)
            .HasColumnName("metadata")
            .HasColumnType("jsonb");

        builder.Property(e => e.EventTime)
            .HasColumnName("event_time")
            .IsRequired();

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("NOW()");

        // Indexes
        builder.HasIndex(e => e.EventType)
            .HasDatabaseName("idx_analytics_events_type");

        builder.HasIndex(e => e.EventTime)
            .HasDatabaseName("idx_analytics_events_time");

        builder.HasIndex(e => e.SessionId)
            .HasDatabaseName("idx_analytics_events_session");

        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("idx_analytics_events_user");

        builder.HasIndex(e => e.ContentSection)
            .HasDatabaseName("idx_analytics_events_section");
    }
}
