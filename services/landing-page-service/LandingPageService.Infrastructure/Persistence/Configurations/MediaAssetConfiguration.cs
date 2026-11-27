// filepath: LandingPageService.Infrastructure/Persistence/Configurations/MediaAssetConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core configuration for MediaAsset entity

using LandingPageService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LandingPageService.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for MediaAsset entity.
/// </summary>
public sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.ToTable("media_assets");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.FileName)
            .HasColumnName("file_name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(e => e.ContentType)
            .HasColumnName("content_type")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.FileSize)
            .HasColumnName("file_size")
            .IsRequired();

        builder.Property(e => e.StorageProvider)
            .HasColumnName("storage_provider")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.StoragePath)
            .HasColumnName("storage_path")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(e => e.PublicUrl)
            .HasColumnName("public_url")
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(e => e.Category)
            .HasColumnName("category")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.AltText)
            .HasColumnName("alt_text")
            .HasMaxLength(500);

        builder.Property(e => e.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true);

        builder.Property(e => e.Version)
            .HasColumnName("version")
            .HasDefaultValue(1);

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("NOW()");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("NOW()");

        builder.Property(e => e.UploadedBy)
            .HasColumnName("uploaded_by");

        // Indexes
        builder.HasIndex(e => e.Category)
            .HasDatabaseName("idx_media_assets_category");

        builder.HasIndex(e => e.IsActive)
            .HasDatabaseName("idx_media_assets_active");

        builder.HasIndex(e => e.StorageProvider)
            .HasDatabaseName("idx_media_assets_provider");
    }
}
