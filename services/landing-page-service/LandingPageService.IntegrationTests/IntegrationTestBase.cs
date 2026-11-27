// filepath: LandingPageService.IntegrationTests/IntegrationTestBase.cs
// layer:    IntegrationTests
// purpose:  Base class for integration tests - real WebApplicationFactory + Testcontainers Postgres

using LandingPageService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace LandingPageService.IntegrationTests;

/// <summary>
/// Boots the real application against a throwaway PostgreSQL container. Each test class
/// gets its own database; the two infrastructure tables are created from the EF model.
/// </summary>
/// <remarks>
/// The container MUST be started before the factory boots. The order is:
///   1. Postgres.StartAsync()   - brings the container up
///   2. Factory.CreateClient()  - boots the app; the WithWebHostBuilder lambda runs and
///      Postgres.GetConnectionString() now succeeds
///   3. EnsureSchemaAsync()     - creates the infrastructure tables
/// If the container is not started first, GetConnectionString() throws
/// InvalidOperationException "Could not find resource".
/// </remarks>
public abstract class IntegrationTestBase : IAsyncLifetime
{
    /// <summary>The test API key used by the app and by SetApiKeyHeader.</summary>
    protected const string TestApiKey = "test-key";

    /// <summary>Test JWT signing key (>=32 chars) required by Program.cs fail-fast validation.</summary>
    private const string TestJwtSecret = "test-jwt-secret-key-for-integration-tests-only-32chars";

    /// <summary>The real application under test.</summary>
    protected readonly WebApplicationFactory<Program> Factory;

    /// <summary>The throwaway PostgreSQL container.</summary>
    protected readonly PostgreSqlContainer Postgres;

    /// <summary>An HTTP client bound to the test server. Assigned in InitializeAsync.</summary>
    protected HttpClient Client { get; private set; } = null!;

    /// <summary>Creates the container and the factory. The client is created in InitializeAsync.</summary>
    protected IntegrationTestBase()
    {
        Postgres = new PostgreSqlBuilder()
            .WithImage("postgres:16-alpine")
            .Build();

        Factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("DATABASE_URL", Postgres.GetConnectionString());
                builder.UseSetting("InterService__ApiKey", TestApiKey);
                builder.UseSetting("Jwt__Key", TestJwtSecret);
                builder.UseSetting("Jwt__Issuer", "auth-service");
                builder.UseSetting("Jwt__Audience", "portfolio-api");
            });
    }

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        await Postgres.StartAsync();
        Environment.SetEnvironmentVariable("DATABASE_URL", Postgres.GetConnectionString());
        Environment.SetEnvironmentVariable("InterService__ApiKey", TestApiKey);
        Environment.SetEnvironmentVariable("JWT_SECRET", TestJwtSecret);
        Client = Factory.CreateClient();
        await EnsureSchemaAsync();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        Client.Dispose();
        Factory.Dispose();
        await Postgres.StopAsync();
    }

    private async Task EnsureSchemaAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
    }

    /// <summary>Sets the X-Api-Key header with the test key.</summary>
    /// <param name="client">The client to modify.</param>
    protected void SetApiKeyHeader(HttpClient client)
    {
        if (!client.DefaultRequestHeaders.Contains("X-Api-Key"))
        {
            client.DefaultRequestHeaders.Add("X-Api-Key", TestApiKey);
        }
    }
}
