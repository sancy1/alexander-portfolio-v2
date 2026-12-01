// File: ProjectService.Infrastructure/Persistence/AppDbContext.cs
// Purpose: DbContext for project-service. Schema-isolated to "project" — no cross-schema
//          foreign keys; auth references are logical UUIDs only.

using System.Reflection;
using Microsoft.EntityFrameworkCore;
using ProjectService.Domain.Entities;

namespace ProjectService.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Outbox entities (contract mirror of project.outbox_*)
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<OutboxMessageConsumer> OutboxMessageConsumers => Set<OutboxMessageConsumer>();

    // Inbox (inbound event staging — reserved for future producers)
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    // Showcase projects + taxonomy
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectCategory> ProjectCategories => Set<ProjectCategory>();

    // Versioning + audit
    public DbSet<ProjectVersion> ProjectVersions => Set<ProjectVersion>();
    public DbSet<ProjectAuditLog> ProjectAuditLogs => Set<ProjectAuditLog>();

    // Interactive demo sessions
    public DbSet<DemoSession> DemoSessions => Set<DemoSession>();

    // Draft preview tokens
    public DbSet<PreviewToken> PreviewTokens => Set<PreviewToken>();

    // Media (ImageKit-hosted assets: screenshots, demo assets)
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Automatically applies all IEntityTypeConfiguration<T> classes in this assembly.
        modelBuilder.HasDefaultSchema("project");
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
