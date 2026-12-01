// File: ProjectService.Infrastructure/Persistence/Configurations/DemoSessionConfiguration.cs
// layer:    Infrastructure / Persistence
// purpose:  EF Core mapping for DemoSession (interactive demo tracking).

using ProjectService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ProjectService.Infrastructure.Persistence.Configurations;

public sealed class DemoSessionConfiguration : IEntityTypeConfiguration<DemoSession>
{
    public void Configure(EntityTypeBuilder<DemoSession> b)
    {
        b.ToTable("demo_sessions");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).HasColumnName("id");
        b.Property(s => s.ProjectId).HasColumnName("project_id").IsRequired();
        b.Property(s => s.VisitorId).HasColumnName("visitor_id").HasMaxLength(100).IsRequired();
        b.Property(s => s.TargetUrl).HasColumnName("target_url").HasMaxLength(2048);
        b.Property(s => s.DemoType).HasColumnName("demo_type").HasMaxLength(50).IsRequired();
        b.Property(s => s.QueryCount).HasColumnName("query_count").IsRequired();
        b.Property(s => s.Status).HasColumnName("status").HasConversion<int>().IsRequired();
        b.Property(s => s.IpAddress).HasColumnName("ip_address").HasMaxLength(45);
        b.Property(s => s.UserAgent).HasColumnName("user_agent").HasMaxLength(500);
        b.Property(s => s.CreatedAt).HasColumnName("created_at").IsRequired();
        b.Property(s => s.LastActiveAt).HasColumnName("last_active_at");
        b.Property(s => s.ClosedAt).HasColumnName("closed_at");

        b.HasIndex(s => new { s.ProjectId, s.VisitorId, s.Status });
        b.HasIndex(s => s.CreatedAt);
    }
}
