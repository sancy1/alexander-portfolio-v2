// File: ProjectService.Infrastructure/Persistence/Configurations/PreviewTokenConfiguration.cs
// layer:    Infrastructure / Persistence
// purpose:  EF Core mapping for PreviewToken (draft preview tokens).

using ProjectService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ProjectService.Infrastructure.Persistence.Configurations;

public sealed class PreviewTokenConfiguration : IEntityTypeConfiguration<PreviewToken>
{
    public void Configure(EntityTypeBuilder<PreviewToken> b)
    {
        b.ToTable("preview_tokens");
        b.HasKey(t => t.Id);
        b.Property(t => t.Id).HasColumnName("id");
        b.Property(t => t.ProjectId).HasColumnName("project_id").IsRequired();
        b.Property(t => t.Token).HasColumnName("token").HasMaxLength(128).IsRequired();
        b.Property(t => t.CreatedBy).HasColumnName("created_by").IsRequired();
        b.Property(t => t.ExpiresAt).HasColumnName("expires_at").IsRequired();
        b.Property(t => t.UsedAt).HasColumnName("used_at");
        b.Property(t => t.UseCount).HasColumnName("use_count").IsRequired();
        b.Property(t => t.MaxUses).HasColumnName("max_uses").IsRequired();
        b.Property(t => t.CreatedAt).HasColumnName("created_at").IsRequired();

        b.HasIndex(t => t.Token).IsUnique();
        b.HasIndex(t => t.ProjectId);
        b.HasIndex(t => t.ExpiresAt);
    }
}
