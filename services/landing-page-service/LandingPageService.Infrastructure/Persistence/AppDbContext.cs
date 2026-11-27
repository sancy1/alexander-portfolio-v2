// filepath: LandingPageService.Infrastructure/Persistence/AppDbContext.cs
// Purpose: DbContext for landing-page-service with all entity sets.

using System.Reflection;
using Microsoft.EntityFrameworkCore;
using LandingPageService.Domain.Entities;

namespace LandingPageService.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Outbox/Inbox entities
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<OutboxMessageConsumer> OutboxMessageConsumers => Set<OutboxMessageConsumer>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    // Content entities
    public DbSet<ContentSection> ContentSections => Set<ContentSection>();

    // Media entities
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    // Configuration entities
    public DbSet<SiteConfig> SiteConfigs => Set<SiteConfig>();

    // Analytics entities
    public DbSet<AnalyticsEvent> AnalyticsEvents => Set<AnalyticsEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Automatically applies all IEntityTypeConfiguration<T> classes in this assembly as entities are added.
        modelBuilder.HasDefaultSchema("landing_page");
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
