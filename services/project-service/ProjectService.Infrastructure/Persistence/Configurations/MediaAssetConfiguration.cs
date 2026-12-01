// File: ProjectService.Infrastructure/Persistence/Configurations/MediaAssetConfiguration.cs
// layer:    Infrastructure / Persistence
// purpose:  EF Core mapping for MediaAsset (S29 media).

using ProjectService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ProjectService.Infrastructure.Persistence.Configurations;

public sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> b)
    {
        b.ToTable("media_assets");
        b.HasKey(m => m.Id);
        b.Property(m => m.Id).HasColumnName("id");
        b.Property(m => m.OwnerId).HasColumnName("owner_id").IsRequired();
        b.Property(m => m.FileName).HasColumnName("file_name").HasMaxLength(255).IsRequired();
        b.Property(m => m.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
        b.Property(m => m.FileSize).HasColumnName("file_size").IsRequired();
        b.Property(m => m.ImageKitFileId).HasColumnName("imagekit_file_id").HasMaxLength(255).IsRequired();
        b.Property(m => m.Url).HasColumnName("url").HasMaxLength(1024).IsRequired();
        b.Property(m => m.ThumbnailUrl).HasColumnName("thumbnail_url").HasMaxLength(1024);
        b.Property(m => m.Folder).HasColumnName("folder").HasMaxLength(100).IsRequired();
        b.Property(m => m.AltText).HasColumnName("alt_text").HasMaxLength(500);
        b.Property(m => m.IsActive).HasColumnName("is_active").IsRequired();
        b.Property(m => m.CreatedAt).HasColumnName("created_at").IsRequired();
        b.Property(m => m.DeletedAt).HasColumnName("deleted_at");

        b.HasIndex(m => m.OwnerId);
        b.HasIndex(m => m.ImageKitFileId).IsUnique();
    }
}
