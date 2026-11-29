// File: BlogService.Infrastructure/Persistence/Configurations/ReportConfiguration.cs
// layer:    Infrastructure / Persistence / Configurations
// purpose:  EF Core mapping for reports (S24).

using BlogService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlogService.Infrastructure.Persistence.Configurations;

public sealed class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.ToTable("reports", "blog", t =>
        {
            t.HasCheckConstraint("chk_reports_target", "target_type IN ('post','comment')");
            t.HasCheckConstraint("chk_reports_status", "status IN ('open','resolved','dismissed')");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.TargetType).HasColumnName("target_type").HasColumnType("varchar(20)").IsRequired();
        builder.Property(e => e.TargetId).HasColumnName("target_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.ReporterId).HasColumnName("reporter_id").HasColumnType("uuid").IsRequired();
        builder.Property(e => e.Reason).HasColumnName("reason").HasColumnType("varchar(500)").IsRequired();
        builder.Property(e => e.Status).HasColumnName("status").HasColumnType("varchar(20)").IsRequired()
            .HasDefaultValue("open");
        builder.Property(e => e.ResolvedBy).HasColumnName("resolved_by").HasColumnType("uuid");
        builder.Property(e => e.ResolvedAt).HasColumnName("resolved_at").HasColumnType("timestamptz");
        builder.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz")
            .IsRequired().HasDefaultValueSql("now()");

        builder.HasIndex(e => new { e.TargetType, e.TargetId })
            .HasDatabaseName("ix_reports_target");
        builder.HasIndex(e => new { e.Status, e.CreatedAt })
            .HasDatabaseName("ix_reports_status");
    }
}
