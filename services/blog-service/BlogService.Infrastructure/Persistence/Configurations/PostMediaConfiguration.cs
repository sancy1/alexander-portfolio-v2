// File: BlogService.Infrastructure/Persistence/Configurations/PostMediaConfiguration.cs
// layer:    Infrastructure / Persistence
// purpose:  EF Core mapping for PostMedia join table (S36).

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class PostMediaConfiguration : IEntityTypeConfiguration<PostMedia>
{
    public void Configure(EntityTypeBuilder<PostMedia> b)
    {
        b.ToTable("post_media");
        b.HasKey(m => m.Id);
        b.Property(m => m.Id).HasColumnName("id");
        b.Property(m => m.PostId).HasColumnName("post_id").IsRequired();
        b.Property(m => m.MediaAssetId).HasColumnName("media_asset_id").IsRequired();
        b.Property(m => m.Role).HasColumnName("role").HasMaxLength(20).IsRequired();
        b.Property(m => m.Position).HasColumnName("position").IsRequired();
        b.Property(m => m.AltText).HasColumnName("alt_text").HasMaxLength(500);
        b.Property(m => m.CreatedAt).HasColumnName("created_at").IsRequired();

        b.HasOne(m => m.Post).WithMany().HasForeignKey(m => m.PostId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(m => m.MediaAsset).WithMany().HasForeignKey(m => m.MediaAssetId).OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(m => new { m.PostId, m.Position });
        b.HasIndex(m => m.MediaAssetId);
    }
}
