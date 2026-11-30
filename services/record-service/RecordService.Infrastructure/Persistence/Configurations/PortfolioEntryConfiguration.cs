// File: RecordService.Infrastructure/Persistence/Configurations/PortfolioEntryConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for PortfolioEntry to record.portfolio_entries

using RecordService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace RecordService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the PortfolioEntry entity to the record.portfolio_entries table:
/// section vocabulary CHECK, per-member ordering, jsonb extra payload,
/// and the (member_id, section, sort_order) read index.
/// </summary>
public sealed class PortfolioEntryConfiguration : IEntityTypeConfiguration<PortfolioEntry>
{
    public void Configure(EntityTypeBuilder<PortfolioEntry> builder)
    {
        builder.ToTable("portfolio_entries", t =>
        {
            t.HasCheckConstraint("chk_portfolio_entries_section",
                "section IN ('about','projects','interest','resume','experience','technology','awards','certifications','contact','now')");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.MemberId).HasColumnName("member_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.Section).HasColumnName("section").HasColumnType("varchar(30)").IsRequired();
        builder.Property(e => e.SortOrder).HasColumnName("sort_order").HasColumnType("integer").IsRequired()
            .HasDefaultValue(0);
        builder.Property(e => e.Title).HasColumnName("title").HasColumnType("varchar(160)").IsRequired();
        builder.Property(e => e.Subtitle).HasColumnName("subtitle").HasColumnType("varchar(180)");
        builder.Property(e => e.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(e => e.Tags).HasColumnName("tags").HasColumnType("varchar(500)");
        builder.Property(e => e.Url).HasColumnName("url").HasColumnType("varchar(1000)");
        builder.Property(e => e.Slug).HasColumnName("slug").HasColumnType("varchar(80)");
        builder.Property(e => e.Extra).HasColumnName("extra").HasColumnType("jsonb");

        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired()
            .HasDefaultValueSql("now()");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");

        // Public profile read path: all entries for one member, grouped by section.
        builder.HasIndex(e => new { e.MemberId, e.Section, e.SortOrder })
            .HasDatabaseName("idx_portfolio_entries_member_section");

        // Stable per-member slug for detail pages (F7). Unique when present.
        builder.HasIndex(e => new { e.MemberId, e.Slug })
            .IsUnique()
            .HasFilter("slug IS NOT NULL")
            .HasDatabaseName("ux_portfolio_entries_member_slug");
    }
}
