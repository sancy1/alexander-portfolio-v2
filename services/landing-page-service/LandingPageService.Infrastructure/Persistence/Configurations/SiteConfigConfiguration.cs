// filepath: LandingPageService.Infrastructure/Persistence/Configurations/SiteConfigConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core configuration for SiteConfig entity

using LandingPageService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LandingPageService.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for SiteConfig entity.
/// </summary>
public sealed class SiteConfigConfiguration : IEntityTypeConfiguration<SiteConfig>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SiteConfig> builder)
    {
        builder.ToTable("site_configs");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.ConfigKey)
            .HasColumnName("config_key")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.ConfigValue)
            .HasColumnName("config_value")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(e => e.Description)
            .HasColumnName("description")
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

        builder.Property(e => e.UpdatedBy)
            .HasColumnName("updated_by");

        // Indexes
        builder.HasIndex(e => e.ConfigKey)
            .IsUnique()
            .HasDatabaseName("idx_site_configs_key");

        builder.HasIndex(e => e.IsActive)
            .HasDatabaseName("idx_site_configs_active");
    }
}
