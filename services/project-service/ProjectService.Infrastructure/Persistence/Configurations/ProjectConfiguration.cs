// File: ProjectService.Infrastructure/Persistence/Configurations/ProjectConfiguration.cs
// layer:    Infrastructure / Persistence
// purpose:  EF Core mapping for Project (public showcase grid + detail page).

using ProjectService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ProjectService.Infrastructure.Persistence.Configurations;

public sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> b)
    {
        b.ToTable("projects");
        b.HasKey(p => p.Id);
        b.Property(p => p.Id).HasColumnName("id");
        b.Property(p => p.Slug).HasColumnName("slug").HasMaxLength(160).IsRequired();
        b.Property(p => p.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        b.Property(p => p.Description).HasColumnName("description").HasMaxLength(500).IsRequired();
        b.Property(p => p.Tags).HasColumnName("tags").HasMaxLength(500);
        b.Property(p => p.CategoryId).HasColumnName("category_id").IsRequired();
        b.Property(p => p.Tab).HasColumnName("tab").HasConversion<int>().IsRequired();
        b.Property(p => p.Year).HasColumnName("year").IsRequired();
        b.Property(p => p.IsFeatured).HasColumnName("is_featured").IsRequired();
        b.Property(p => p.IconKey).HasColumnName("icon_key").HasMaxLength(50).IsRequired();
        b.Property(p => p.HueFrom).HasColumnName("hue_from").HasMaxLength(20).IsRequired();
        b.Property(p => p.HueTo).HasColumnName("hue_to").HasMaxLength(20).IsRequired();
        b.Property(p => p.SortOrder).HasColumnName("sort_order").IsRequired();
        b.Property(p => p.Status).HasColumnName("status").HasConversion<int>().IsRequired();
        b.Property(p => p.PublishedAt).HasColumnName("published_at");
        b.Property(p => p.Content).HasColumnName("content").HasColumnType("jsonb");
        b.Property(p => p.Seo).HasColumnName("seo").HasColumnType("jsonb");
        b.Property(p => p.Links).HasColumnName("links").HasColumnType("jsonb");
        b.Property(p => p.Demo).HasColumnName("demo").HasColumnType("jsonb");
        b.Property(p => p.Version).HasColumnName("version").IsRequired();
        b.Property(p => p.CreatedBy).HasColumnName("created_by").IsRequired();
        b.Property(p => p.UpdatedBy).HasColumnName("updated_by");
        b.Property(p => p.CreatedAt).HasColumnName("created_at").IsRequired();
        b.Property(p => p.UpdatedAt).HasColumnName("updated_at");

        b.HasIndex(p => p.Slug).IsUnique();
        b.HasIndex(p => new { p.Status, p.Tab, p.SortOrder });
        b.HasIndex(p => p.CategoryId);
        b.HasIndex(p => p.PublishedAt);

        // Seed: 11 showcase projects extracted from the frontend template
        // (docs/new tasks/project/projects.md §2.3). desc/hue/icon are
        // placeholders — refine via admin CRUD.
        var seedAdmin = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var seedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var aiMl = Guid.Parse("e3e8da93-42fe-422c-a59b-ba098cd93d14");
        var webApp = Guid.Parse("da4f41a4-3910-48c2-b398-0f8eda718f68");
        var backend = Guid.Parse("84e6741f-2f85-4fd7-80e5-38c483961ee9");
        var fullStack = Guid.Parse("7a5ace3c-adc0-4b1a-ab74-df6272358ad5");

        Project Seed(string id, string slug, string name, string desc, string tags,
            Guid cat, ProjectTab tab, int year, bool featured, string icon,
            string hueFrom, string hueTo, int order) => new()
        {
            Id = Guid.Parse(id), Slug = slug, Name = name, Description = desc, Tags = tags,
            CategoryId = cat, Tab = tab, Year = year, IsFeatured = featured,
            IconKey = icon, HueFrom = hueFrom, HueTo = hueTo, SortOrder = order,
            Status = ProjectStatus.Published, PublishedAt = seedDate,
            Version = 1, CreatedBy = seedAdmin, CreatedAt = seedDate,
        };

        b.HasData(
            Seed("50b28c55-c8a1-4111-b4a4-9b88a4aebad6", "ai-weather-rag", "AI Weather RAG Agent",
                "RAG-powered weather assistant with source citations.", "Next.js,LangChain,PostgreSQL",
                aiMl, ProjectTab.Featured, 2024, true, "bot", "#6366f1", "#d946ef", 1),
            Seed("b19d270a-3928-4116-b5a9-6f270dce04af", "microservice-portfolio", "Microservice Portfolio",
                "Event-driven microservices portfolio platform.", "React,Node.js,PostgreSQL",
                fullStack, ProjectTab.Featured, 2024, true, "layers", "#0ea5e9", "#6366f1", 2),
            Seed("8d4ed8d3-6e68-4664-9336-67dbcce0e261", "ai-blog-assistant", "AI Blog Assistant",
                "LLM-assisted blog drafting and editing.", "LangChain,OpenAI,PostgreSQL",
                aiMl, ProjectTab.Personal, 2024, false, "bot", "#8b5cf6", "#ec4899", 3),
            Seed("372b2567-11cd-41e9-81a4-051403a4c93f", "code-explain-agent", "Code Explain Agent",
                "Explain-any-codebase agent with streaming answers.", "Python,OpenAI,Streamlit",
                aiMl, ProjectTab.Experimental, 2024, false, "terminal", "#f59e0b", "#ef4444", 4),
            Seed("8d787a6b-b5dc-405f-a012-3b06ea647305", "taskflow-pro", "TaskFlow Pro",
                "Full-stack task management with real-time sync.", "Next.js,Prisma,Tailwind",
                fullStack, ProjectTab.Personal, 2024, false, "layers", "#10b981", "#0ea5e9", 5),
            Seed("7d75c631-d04e-423f-ac2b-e74db4bbe1e1", "devops-toolkit", "DevOps Toolkit",
                "CLI toolkit for deployment and infrastructure tasks.", "Docker,Bash,Python",
                backend, ProjectTab.Personal, 2023, false, "server", "#64748b", "#334155", 6),
            Seed("41ea3de2-d8b2-4e4b-9dc9-7c32a582ec27", "shopease", "ShopEase",
                "E-commerce storefront with Stripe payments.", "Next.js,Stripe,PostgreSQL",
                webApp, ProjectTab.Personal, 2023, false, "globe", "#f97316", "#eab308", 7),
            Seed("dd3d51b8-e5d6-45e5-bd81-877a5e0f8d0c", "fittrack", "FitTrack",
                "Fitness tracking mobile app.", "React Native,Firebase,Redux",
                webApp, ProjectTab.Personal, 2023, false, "activity", "#22c55e", "#84cc16", 8),
            Seed("1c8b7bc4-0cfc-4b32-8b48-15d4faec2e07", "devtools-cli", "DevTools CLI",
                "Developer CLI utilities and scaffolding tools.", "Node.js,Commander.js",
                backend, ProjectTab.Experimental, 2022, false, "terminal", "#a855f7", "#6366f1", 9),
            Seed("584c4935-6503-417f-a535-198ff11de931", "portfolio-v1", "Portfolio v1",
                "First-generation personal portfolio site.", "Next.js,Tailwind CSS",
                webApp, ProjectTab.Personal, 2022, false, "globe", "#06b6d4", "#3b82f6", 10),
            Seed("c6bae2d6-9c3b-46c8-9aee-9ddfeef4ab02", "neural-playground", "Neural Playground",
                "Neural network experimentation sandbox.", "Python,TensorFlow",
                aiMl, ProjectTab.Experimental, 2024, false, "cpu", "#ec4899", "#8b5cf6", 11));
    }
}
