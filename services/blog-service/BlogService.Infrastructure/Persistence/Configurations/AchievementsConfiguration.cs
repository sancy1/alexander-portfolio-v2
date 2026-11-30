// File: BlogService.Infrastructure/Persistence/Configurations/AchievementsConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for achievements + user unlocks (S26).

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class AchievementConfiguration : IEntityTypeConfiguration<Achievement>
{
    public void Configure(EntityTypeBuilder<Achievement> builder)
    {
        builder.ToTable("achievements", "blog", t =>
        {
            t.HasCheckConstraint("chk_achievements_metric",
                "metric IN ('posts','followers','reads','comments','likes','shares')");
        });
        builder.HasKey(e => e.Key);
        builder.Property(e => e.Key).HasColumnName("key").HasColumnType("varchar(50)");
        builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(120)").IsRequired();
        builder.Property(e => e.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(e => e.Metric).HasColumnName("metric").HasColumnType("varchar(20)").IsRequired();
        builder.Property(e => e.Threshold).HasColumnName("threshold").HasColumnType("bigint").IsRequired();
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
    }
}

public sealed class UserAchievementConfiguration : IEntityTypeConfiguration<UserAchievement>
{
    public void Configure(EntityTypeBuilder<UserAchievement> builder)
    {
        builder.ToTable("user_achievements", "blog");
        builder.HasKey(e => new { e.UserId, e.AchievementKey });
        builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("uuid");
        builder.Property(e => e.AchievementKey).HasColumnName("achievement_key").HasColumnType("varchar(50)");
        builder.Property(e => e.EarnedAt).HasColumnName("earned_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.HasIndex(e => e.AchievementKey).HasDatabaseName("ix_user_achievements_key");
    }
}
