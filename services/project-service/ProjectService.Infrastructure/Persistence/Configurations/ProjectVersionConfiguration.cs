// File: ProjectService.Infrastructure/Persistence/Configurations/ProjectVersionConfiguration.cs
// layer:    Infrastructure / Persistence
// purpose:  EF Core mapping for ProjectVersion (publish-time snapshots).

using ProjectService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ProjectService.Infrastructure.Persistence.Configurations;

public sealed class ProjectVersionConfiguration : IEntityTypeConfiguration<ProjectVersion>
{
    public void Configure(EntityTypeBuilder<ProjectVersion> b)
    {
        b.ToTable("project_versions");
        b.HasKey(v => v.Id);
        b.Property(v => v.Id).HasColumnName("id");
        b.Property(v => v.ProjectId).HasColumnName("project_id").IsRequired();
        b.Property(v => v.VersionNumber).HasColumnName("version_number").IsRequired();
        b.Property(v => v.Snapshot).HasColumnName("snapshot").HasColumnType("jsonb").IsRequired();
        b.Property(v => v.CreatedBy).HasColumnName("created_by").IsRequired();
        b.Property(v => v.Note).HasColumnName("note").HasMaxLength(500);
        b.Property(v => v.CreatedAt).HasColumnName("created_at").IsRequired();

        b.HasIndex(v => new { v.ProjectId, v.VersionNumber }).IsUnique();
    }
}
