// File: BlogService.Infrastructure/Persistence/Configurations/PostConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for Post → blog.posts (BLOG_SCHEMA_MERGED.md 4.3)

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class PostConfiguration : IEntityTypeConfiguration<Post>
{
    public void Configure(EntityTypeBuilder<Post> builder)
    {
        builder.ToTable("posts", "blog", t =>
        {
            t.HasCheckConstraint("chk_posts_status",
                "status IN ('draft','scheduled','published','archived')");
            t.HasCheckConstraint("chk_posts_origin",
                "origin IN ('manual','ai_assisted','autonomous','imported')");
            t.HasCheckConstraint("chk_posts_featured",
                "featured = false OR status = 'published'");
            t.HasCheckConstraint("chk_posts_scheduled_at",
                "scheduled_at IS NULL OR status = 'scheduled' OR published_at IS NOT NULL");
            t.HasCheckConstraint("chk_posts_word_count", "word_count >= 0");
            t.HasCheckConstraint("chk_posts_read_minutes", "read_minutes >= 1");
            t.HasCheckConstraint("chk_posts_counters",
                "view_count >= 0 AND like_count >= 0 AND dislike_count >= 0 " +
                "AND comment_count >= 0 AND share_count >= 0 AND bookmark_count >= 0");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.AuthorId).HasColumnName("author_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.Title).HasColumnName("title").HasColumnType("varchar(300)").IsRequired();
        builder.Property(e => e.Slug).HasColumnName("slug").HasColumnType("varchar(350)").IsRequired();
        builder.Property(e => e.Excerpt).HasColumnName("excerpt").HasColumnType("text");
        builder.Property(e => e.BodyHtml).HasColumnName("body_html").HasColumnType("text").IsRequired()
            .HasDefaultValue("");
        builder.Property(e => e.BodyMarkdown).HasColumnName("body_markdown").HasColumnType("text");
        builder.Property(e => e.BodyText).HasColumnName("body_text").HasColumnType("text");
        builder.Property(e => e.Status).HasColumnName("status").HasColumnType("varchar(20)").IsRequired()
            .HasDefaultValue("draft");
        builder.Property(e => e.Origin).HasColumnName("origin").HasColumnType("varchar(20)").IsRequired()
            .HasDefaultValue("manual");
        builder.Property(e => e.CategoryId).HasColumnName("category_id").HasColumnType("uuid");
        builder.Property(e => e.CoverImageUrl).HasColumnName("cover_image_url").HasColumnType("text");
        builder.Property(e => e.CoverAssetId).HasColumnName("cover_asset_id").HasColumnType("uuid");
        builder.Property(e => e.Badge).HasColumnName("badge").HasColumnType("varchar(50)");
        builder.Property(e => e.Accent).HasColumnName("accent").HasColumnType("varchar(120)");
        builder.Property(e => e.MetaTitle).HasColumnName("meta_title").HasColumnType("varchar(200)");
        builder.Property(e => e.MetaDescription).HasColumnName("meta_description").HasColumnType("varchar(500)");
        builder.Property(e => e.FocusKeyword).HasColumnName("focus_keyword").HasColumnType("varchar(100)");
        builder.Property(e => e.WordCount).HasColumnName("word_count").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.ReadMinutes).HasColumnName("read_minutes").HasColumnType("integer").IsRequired()
            .HasDefaultValue(1);
        builder.Property(e => e.Featured).HasColumnName("featured").HasColumnType("boolean").IsRequired()
            .HasDefaultValue(false);
        builder.Property(e => e.ViewCount).HasColumnName("view_count").HasColumnType("bigint").IsRequired()
            .HasDefaultValue(0L);
        builder.Property(e => e.LikeCount).HasColumnName("like_count").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.DislikeCount).HasColumnName("dislike_count").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.CommentCount).HasColumnName("comment_count").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.ShareCount).HasColumnName("share_count").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.BookmarkCount).HasColumnName("bookmark_count").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.PublishedAt).HasColumnName("published_at").HasColumnType("timestamptz");
        builder.Property(e => e.ScheduledAt).HasColumnName("scheduled_at").HasColumnType("timestamptz");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");

        // Optimistic concurrency: app-incremented version column (S08).
        builder.Property(e => e.Version)
            .HasColumnName("version")
            .HasColumnType("integer")
            .IsRequired()
            .HasDefaultValue(1)
            .IsConcurrencyToken();

        builder.Property(e => e.IsDeleted).HasColumnName("is_deleted").HasColumnType("boolean").IsRequired()
            .HasDefaultValue(false);
        builder.Property(e => e.DeletedAt).HasColumnName("deleted_at").HasColumnType("timestamptz");
        builder.Property(e => e.DeletedReason).HasColumnName("deleted_reason").HasColumnType("text");
        builder.Property(e => e.PermanentDeleteAt).HasColumnName("permanent_delete_at").HasColumnType("timestamptz");

        builder.HasOne(e => e.Category)
            .WithMany()
            .HasForeignKey(e => e.CategoryId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(e => e.PostTags)
            .WithOne(pt => pt.Post!)
            .HasForeignKey(pt => pt.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        // ---- Indexes (BLOG_SCHEMA_MERGED.md 4.3) ----

        // Slug reusable after soft delete (C22)
        builder.HasIndex(e => e.Slug)
            .IsUnique()
            .HasDatabaseName("ux_posts_slug")
            .HasFilter("is_deleted = false");

        // One live post per author+title
        builder.HasIndex(e => new { e.AuthorId, e.Title })
            .IsUnique()
            .HasDatabaseName("ux_posts_author_title")
            .HasFilter("is_deleted = false");

        builder.HasIndex(e => e.AuthorId)
            .HasDatabaseName("ix_posts_author")
            .HasFilter("is_deleted = false");

        builder.HasIndex(e => new { e.Status, e.PublishedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_posts_feed")
            .HasFilter("is_deleted = false");

        builder.HasIndex(e => new { e.CategoryId, e.PublishedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_posts_category_feed")
            .HasFilter("status = 'published' AND is_deleted = false");

        builder.HasIndex(e => new { e.Featured, e.PublishedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_posts_featured")
            .HasFilter("featured AND status = 'published' AND is_deleted = false");

        builder.HasIndex(e => e.ScheduledAt)
            .HasDatabaseName("ix_posts_scheduled")
            .HasFilter("status = 'scheduled' AND is_deleted = false");

        builder.HasIndex(e => e.Origin)
            .HasDatabaseName("ix_posts_origin");
    }
}
