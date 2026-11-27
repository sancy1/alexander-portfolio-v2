// filepath: LandingPageService.Infrastructure/Persistence/Configurations/ContentSectionConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core configuration for ContentSection entity

using LandingPageService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LandingPageService.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for ContentSection entity.
/// </summary>
public sealed class ContentSectionConfiguration : IEntityTypeConfiguration<ContentSection>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ContentSection> builder)
    {
        builder.ToTable("content_sections");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.SectionType)
            .HasColumnName("section_type")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.Content)
            .HasColumnName("content")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(e => e.IsPublished)
            .HasColumnName("is_published")
            .HasDefaultValue(true);

        builder.Property(e => e.DisplayOrder)
            .HasColumnName("display_order")
            .HasDefaultValue(0);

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
        builder.HasIndex(e => e.SectionType)
            .HasDatabaseName("idx_content_sections_type");

        builder.HasIndex(e => e.IsPublished)
            .HasDatabaseName("idx_content_sections_published");

        builder.HasIndex(e => new { e.SectionType, e.DisplayOrder })
            .HasDatabaseName("idx_content_sections_type_order");
    }
}
