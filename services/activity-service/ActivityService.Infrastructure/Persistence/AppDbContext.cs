// File: ActivityService.Infrastructure/Persistence/AppDbContext.cs
// Purpose: DbContext for activity-service. Schema-isolated to "activity".

using System.Reflection;
using ActivityService.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ActivityService.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<ActivityEvent> ActivityEvents => Set<ActivityEvent>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("activity");
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
