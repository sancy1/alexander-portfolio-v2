// File: RecordService.Infrastructure/Persistence/AppDbContext.cs
// Purpose: DbContext for record-service. Schema-isolated to "record" — no cross-schema
//          foreign keys; auth references are logical UUIDs only.

using System.Reflection;
using Microsoft.EntityFrameworkCore;
using RecordService.Domain.Entities;

namespace RecordService.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Outbox entities (contract mirror of record.outbox_*)
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<OutboxMessageConsumer> OutboxMessageConsumers => Set<OutboxMessageConsumer>();

    // Inbox + member projection (auth event consumption)
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<RecordMember> RecordMembers => Set<RecordMember>();

    // Community record content
    public DbSet<PortfolioEntry> PortfolioEntries => Set<PortfolioEntry>();

    // Media (ImageKit-hosted assets: resume files, certificates, project attachments)
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Automatically applies all IEntityTypeConfiguration<T> classes in this assembly.
        modelBuilder.HasDefaultSchema("record");
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
