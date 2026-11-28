// File: BlogService.Infrastructure/Persistence/Configurations/TaxonomyConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mappings for Category, Tag, PostTag → blog schema (4.2)

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories", "blog", t =>
        {
            t.HasCheckConstraint("chk_categories_slug", "slug ~ '^[a-z0-9]+(?:-[a-z0-9]+)*$'");
            t.HasCheckConstraint("chk_categories_sort_order", "sort_order >= 0");
            t.HasCheckConstraint("chk_categories_post_count", "post_count >= 0");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(100)").IsRequired();
        builder.Property(e => e.Slug).HasColumnName("slug").HasColumnType("varchar(120)").IsRequired();
        builder.HasIndex(e => e.Slug).IsUnique().HasDatabaseName("ux_categories_slug");
        builder.Property(e => e.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(e => e.Icon).HasColumnName("icon").HasColumnType("varchar(80)");
        builder.Property(e => e.Accent).HasColumnName("accent").HasColumnType("varchar(120)");
        builder.Property(e => e.SortOrder).HasColumnName("sort_order").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.PostCount).HasColumnName("post_count").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.IsActive).HasColumnName("is_active").HasColumnType("boolean").IsRequired()
            .HasDefaultValue(true);
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");

        builder.HasIndex(e => e.Name).HasDatabaseName("ix_categories_name");
    }
}

public sealed class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("tags", "blog", t =>
        {
            t.HasCheckConstraint("chk_tags_slug", "slug ~ '^[a-z0-9]+(?:-[a-z0-9]+)*$'");
            t.HasCheckConstraint("chk_tags_post_count", "post_count >= 0");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(80)").IsRequired();
        builder.Property(e => e.NormalizedName).HasColumnName("normalized_name").HasColumnType("varchar(80)").IsRequired();
        builder.HasIndex(e => e.NormalizedName).IsUnique().HasDatabaseName("ux_tags_normalized_name");
        builder.Property(e => e.Slug).HasColumnName("slug").HasColumnType("varchar(100)").IsRequired();
        builder.HasIndex(e => e.Slug).IsUnique().HasDatabaseName("ux_tags_slug");
        builder.Property(e => e.PostCount).HasColumnName("post_count").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.Description).HasColumnName("description").HasColumnType("varchar(300)");
        builder.Property(e => e.IsActive).HasColumnName("is_active").HasColumnType("boolean").IsRequired()
            .HasDefaultValue(true);
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");

        // Trigram GIN index for autocomplete — added via raw SQL in migration
        // (pg_trgm extension required; see BLOG_SCHEMA_MERGED.md section 2).
    }
}

public sealed class PostTagConfiguration : IEntityTypeConfiguration<PostTag>
{
    public void Configure(EntityTypeBuilder<PostTag> builder)
    {
        builder.ToTable("post_tags", "blog");

        builder.HasKey(e => new { e.PostId, e.TagId });
        builder.Property(e => e.PostId).HasColumnName("post_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.TagId).HasColumnName("tag_id").HasColumnType("uuid").IsRequired();

        builder.HasOne(e => e.Post)
            .WithMany(p => p.PostTags)
            .HasForeignKey(e => e.PostId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(e => e.Tag)
            .WithMany()
            .HasForeignKey(e => e.TagId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => new { e.TagId, e.PostId })
            .HasDatabaseName("ix_post_tags_tag_post");
    }
}
