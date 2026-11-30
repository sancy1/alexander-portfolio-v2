// File: BlogService.Infrastructure/Persistence/Configurations/ModerationConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for moderation actions + blocked users (S24).

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class ModerationActionConfiguration : IEntityTypeConfiguration<ModerationAction>
{
    public void Configure(EntityTypeBuilder<ModerationAction> builder)
    {
        builder.ToTable("moderation_actions", "blog", t =>
        {
            t.HasCheckConstraint("chk_moderation_target_type",
                "target_type IN ('post','comment','user')");
            t.HasCheckConstraint("chk_moderation_action",
                "action IN ('remove','restore','warn','suspend','unsuspend','hide','unhide')");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.TargetType).HasColumnName("target_type").HasColumnType("varchar(20)").IsRequired();
        builder.Property(e => e.TargetId).HasColumnName("target_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.Action).HasColumnName("action").HasColumnType("varchar(20)").IsRequired();
        builder.Property(e => e.ModeratorId).HasColumnName("moderator_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.Reason).HasColumnName("reason").HasColumnType("varchar(500)");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.HasIndex(e => new { e.TargetType, e.TargetId })
            .HasDatabaseName("ix_moderation_actions_target");
        builder.HasIndex(e => e.CreatedAt).HasDatabaseName("ix_moderation_actions_time");
    }
}

public sealed class BlockedUserConfiguration : IEntityTypeConfiguration<BlockedUser>
{
    public void Configure(EntityTypeBuilder<BlockedUser> builder)
    {
        builder.ToTable("blocked_users", "blog", t =>
        {
            t.HasCheckConstraint("chk_blocked_not_self", "blocker_id <> blocked_id");
        });
        builder.HasKey(e => new { e.BlockerId, e.BlockedId });
        builder.Property(e => e.BlockerId).HasColumnName("blocker_id").HasColumnType("uuid");
        builder.Property(e => e.BlockedId).HasColumnName("blocked_id").HasColumnType("uuid");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.HasIndex(e => e.BlockedId).HasDatabaseName("ix_blocked_users_blocked");
    }
}
