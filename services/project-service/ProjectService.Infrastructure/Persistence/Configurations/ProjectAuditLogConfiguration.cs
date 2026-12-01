// File: ProjectService.Infrastructure/Persistence/Configurations/ProjectAuditLogConfiguration.cs
// layer:    Infrastructure / Persistence
// purpose:  EF Core mapping for ProjectAuditLog (append-only audit trail).

using ProjectService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ProjectService.Infrastructure.Persistence.Configurations;

public sealed class ProjectAuditLogConfiguration : IEntityTypeConfiguration<ProjectAuditLog>
{
    public void Configure(EntityTypeBuilder<ProjectAuditLog> b)
    {
        b.ToTable("project_audit_log");
        b.HasKey(a => a.Id);
        b.Property(a => a.Id).HasColumnName("id");
        b.Property(a => a.EntityType).HasColumnName("entity_type").HasMaxLength(50).IsRequired();
        b.Property(a => a.EntityId).HasColumnName("entity_id").IsRequired();
        b.Property(a => a.Action).HasColumnName("action").HasMaxLength(50).IsRequired();
        b.Property(a => a.ActorId).HasColumnName("actor_id").IsRequired();
        b.Property(a => a.Summary).HasColumnName("summary").HasMaxLength(500);
        b.Property(a => a.Details).HasColumnName("details").HasColumnType("jsonb");
        b.Property(a => a.IpAddress).HasColumnName("ip_address").HasMaxLength(45);
        b.Property(a => a.CreatedAt).HasColumnName("created_at").IsRequired();

        b.HasIndex(a => new { a.EntityType, a.EntityId, a.CreatedAt });
        b.HasIndex(a => a.ActorId);
    }
}
