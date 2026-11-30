// File: BlogService.Infrastructure/Persistence/Configurations/CommentConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for comments (S23).

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.ToTable("comments", "blog", t =>
        {
            t.HasCheckConstraint("chk_comments_status",
                "status IN ('visible','hidden','deleted')");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.PostId).HasColumnName("post_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.AuthorId).HasColumnName("author_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.ParentId).HasColumnName("parent_id").HasColumnType("uuid");
        builder.Property(e => e.BodyHtml).HasColumnName("body_html").HasColumnType("text").IsRequired();
        builder.Property(e => e.BodyText).HasColumnName("body_text").HasColumnType("text").IsRequired()
            .HasDefaultValue("");
        builder.Property(e => e.Status).HasColumnName("status").HasColumnType("varchar(20)").IsRequired()
            .HasDefaultValue("visible");
        builder.Property(e => e.LikeCount).HasColumnName("like_count").HasColumnType("integer")
            .IsRequired().HasDefaultValue(0);
        builder.Property(e => e.IsPinned).HasColumnName("is_pinned").HasColumnType("boolean")
            .IsRequired().HasDefaultValue(false);
        builder.Property(e => e.EditedAt).HasColumnName("edited_at").HasColumnType("timestamptz");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");
        builder.Property(e => e.DeletedAt).HasColumnName("deleted_at").HasColumnType("timestamptz");

        builder.HasIndex(e => new { e.PostId, e.Status, e.CreatedAt })
            .HasDatabaseName("ix_comments_post");
        builder.HasIndex(e => e.ParentId).HasDatabaseName("ix_comments_parent");
        builder.HasIndex(e => e.AuthorId).HasDatabaseName("ix_comments_author");
    }
}
