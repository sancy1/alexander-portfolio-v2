// File: BlogService.Infrastructure/Persistence/Configurations/EngagementConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for reactions/bookmarks/follows (S22).

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class PostReactionConfiguration : IEntityTypeConfiguration<PostReaction>
{
    public void Configure(EntityTypeBuilder<PostReaction> builder)
    {
        builder.ToTable("post_reactions", "blog", t =>
        {
            t.HasCheckConstraint("chk_reactions_type",
                "type IN ('like','dislike','love','helpful','not_helpful')");
        });
        builder.HasKey(e => new { e.PostId, e.UserId });
        builder.Property(e => e.PostId).HasColumnName("post_id").HasColumnType("uuid");
        builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("uuid");
        builder.Property(e => e.Type).HasColumnName("type").HasColumnType("varchar(10)").IsRequired();
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");
        builder.HasIndex(e => e.UserId).HasDatabaseName("ix_reactions_user");
    }
}

public sealed class CommentReactionConfiguration : IEntityTypeConfiguration<CommentReaction>
{
    public void Configure(EntityTypeBuilder<CommentReaction> builder)
    {
        builder.ToTable("comment_reactions", "blog", t =>
        {
            t.HasCheckConstraint("chk_comment_reactions_type", "type IN ('like','dislike')");
        });
        builder.HasKey(e => new { e.CommentId, e.UserId });
        builder.Property(e => e.CommentId).HasColumnName("comment_id").HasColumnType("uuid");
        builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("uuid");
        builder.Property(e => e.Type).HasColumnName("type").HasColumnType("varchar(10)").IsRequired();
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");
        builder.HasIndex(e => e.UserId).HasDatabaseName("ix_comment_reactions_user");
    }
}

public sealed class ShareConfiguration : IEntityTypeConfiguration<Share>
{
    public void Configure(EntityTypeBuilder<Share> builder)
    {
        builder.ToTable("shares", "blog", t =>
        {
            t.HasCheckConstraint("chk_shares_platform",
                "platform IN ('link','twitter','facebook','linkedin','copy')");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.PostId).HasColumnName("post_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("uuid");
        builder.Property(e => e.Platform).HasColumnName("platform").HasColumnType("varchar(20)").IsRequired()
            .HasDefaultValue("link");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.HasIndex(e => e.PostId).HasDatabaseName("ix_shares_post");
        builder.HasIndex(e => new { e.UserId, e.CreatedAt }).HasDatabaseName("ix_shares_user");
    }
}

public sealed class BookmarkConfiguration : IEntityTypeConfiguration<Bookmark>
{
    public void Configure(EntityTypeBuilder<Bookmark> builder)
    {
        builder.ToTable("bookmarks", "blog");
        builder.HasKey(e => new { e.UserId, e.PostId });
        builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("uuid");
        builder.Property(e => e.PostId).HasColumnName("post_id").HasColumnType("uuid");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.HasIndex(e => e.PostId).HasDatabaseName("ix_bookmarks_post");
    }
}

public sealed class FollowConfiguration : IEntityTypeConfiguration<Follow>
{
    public void Configure(EntityTypeBuilder<Follow> builder)
    {
        builder.ToTable("follows", "blog", t =>
        {
            t.HasCheckConstraint("chk_follows_not_self", "follower_id <> followee_id");
        });
        builder.HasKey(e => new { e.FollowerId, e.FolloweeId });
        builder.Property(e => e.FollowerId).HasColumnName("follower_id").HasColumnType("uuid");
        builder.Property(e => e.FolloweeId).HasColumnName("followee_id").HasColumnType("uuid");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.HasIndex(e => e.FolloweeId).HasDatabaseName("ix_follows_followee");
    }
}
