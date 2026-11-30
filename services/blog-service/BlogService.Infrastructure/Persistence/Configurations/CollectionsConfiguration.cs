// File: BlogService.Infrastructure/Persistence/Configurations/CollectionsConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for collections + reading history (S25).

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class CollectionConfiguration : IEntityTypeConfiguration<Collection>
{
    public void Configure(EntityTypeBuilder<Collection> builder)
    {
        builder.ToTable("collections", "blog");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.Name).HasColumnName("name").HasColumnType("varchar(200)").IsRequired();
        builder.Property(e => e.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(e => e.IsPublic).HasColumnName("is_public").HasColumnType("boolean")
            .IsRequired().HasDefaultValue(false);
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");
        builder.HasIndex(e => e.UserId).HasDatabaseName("ix_collections_user");
    }
}

public sealed class CollectionItemConfiguration : IEntityTypeConfiguration<CollectionItem>
{
    public void Configure(EntityTypeBuilder<CollectionItem> builder)
    {
        builder.ToTable("collection_items", "blog");
        builder.HasKey(e => new { e.CollectionId, e.PostId });
        builder.Property(e => e.CollectionId).HasColumnName("collection_id").HasColumnType("uuid");
        builder.Property(e => e.PostId).HasColumnName("post_id").HasColumnType("uuid");
        builder.Property(e => e.AddedAt).HasColumnName("added_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.HasIndex(e => e.PostId).HasDatabaseName("ix_collection_items_post");
    }
}

public sealed class ReadingHistoryConfiguration : IEntityTypeConfiguration<ReadingHistory>
{
    public void Configure(EntityTypeBuilder<ReadingHistory> builder)
    {
        builder.ToTable("reading_history", "blog");
        builder.HasKey(e => new { e.UserId, e.PostId });
        builder.Property(e => e.UserId).HasColumnName("user_id").HasColumnType("uuid");
        builder.Property(e => e.PostId).HasColumnName("post_id").HasColumnType("uuid");
        builder.Property(e => e.FirstReadAt).HasColumnName("first_read_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.Property(e => e.LastReadAt).HasColumnName("last_read_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");
        builder.Property(e => e.ReadCount).HasColumnName("read_count").HasColumnType("integer")
            .IsRequired().HasDefaultValue(1);
        builder.Property(e => e.Progress).HasColumnName("progress").HasColumnType("integer")
            .IsRequired().HasDefaultValue(0);
        builder.HasIndex(e => new { e.UserId, e.LastReadAt })
            .IsDescending(false, true).HasDatabaseName("ix_reading_history_user");
    }
}
