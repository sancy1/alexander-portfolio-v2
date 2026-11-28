
// File: AuthService.Infrastructure/Persistence/DesignTimeDbContextFactory.cs
// Purpose: Factory for design-time DbContext creation (migrations)
// Layer: Infrastructure

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Options;
using AuthService.Application.Common;

namespace AuthService.Infrastructure.Persistence;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        
        // Get connection string from environment variable or use a default
        var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
        
        if (string.IsNullOrEmpty(databaseUrl))
        {
            throw new InvalidOperationException(
                "DATABASE_URL environment variable is required for design-time migrations. " +
                "Set it to the Neon connection string (never hardcode credentials).");
        }
        
        // Route through DatabaseConnectionManager so design-time migrations use the
        // exact same connection string as runtime — including SearchPath=public,
        // which keeps EF history/tables in the correct schema on this shared Neon DB.
        var settings = new DatabaseSettings { ConnectionString = databaseUrl };
        var connectionManager = new DatabaseConnectionManager(Options.Create(settings));
        optionsBuilder.UseNpgsql(connectionManager.BuildOptimizedConnectionString(), npgsql =>
            npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "public"));
        
        return new AppDbContext(optionsBuilder.Options);
    }
}
