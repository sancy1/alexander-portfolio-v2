// File: ProjectService.Infrastructure/Persistence/Configurations/ProjectCategoryConfiguration.cs
// layer:    Infrastructure / Persistence
// purpose:  EF Core mapping for ProjectCategory (admin-managed taxonomy).

using ProjectService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ProjectService.Infrastructure.Persistence.Configurations;

public sealed class ProjectCategoryConfiguration : IEntityTypeConfiguration<ProjectCategory>
{
    public void Configure(EntityTypeBuilder<ProjectCategory> b)
    {
        b.ToTable("project_categories");
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).HasColumnName("id");
        b.Property(c => c.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        b.Property(c => c.IconKey).HasColumnName("icon_key").HasMaxLength(50).IsRequired();
        b.Property(c => c.SortOrder).HasColumnName("sort_order").IsRequired();
        b.Property(c => c.IsActive).HasColumnName("is_active").IsRequired();
        b.Property(c => c.CreatedAt).HasColumnName("created_at").IsRequired();
        b.Property(c => c.UpdatedAt).HasColumnName("updated_at");

        b.HasIndex(c => c.Name).IsUnique();
        b.HasIndex(c => new { c.IsActive, c.SortOrder });

        var seedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        b.HasData(
            new ProjectCategory { Id = Guid.Parse("e3e8da93-42fe-422c-a59b-ba098cd93d14"), Name = "AI / ML", IconKey = "cpu", SortOrder = 1, IsActive = true, CreatedAt = seedDate },
            new ProjectCategory { Id = Guid.Parse("da4f41a4-3910-48c2-b398-0f8eda718f68"), Name = "Web Application", IconKey = "globe", SortOrder = 2, IsActive = true, CreatedAt = seedDate },
            new ProjectCategory { Id = Guid.Parse("84e6741f-2f85-4fd7-80e5-38c483961ee9"), Name = "Backend", IconKey = "server", SortOrder = 3, IsActive = true, CreatedAt = seedDate },
            new ProjectCategory { Id = Guid.Parse("7a5ace3c-adc0-4b1a-ab74-df6272358ad5"), Name = "Full Stack", IconKey = "layers", SortOrder = 4, IsActive = true, CreatedAt = seedDate });
    }
}
