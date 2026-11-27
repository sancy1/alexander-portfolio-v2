// File: AuthService.Infrastructure/Persistence/DatabaseConnectionHealthCheck.cs
// Purpose: Enhanced database connection health check with retry logic
// Layer: Infrastructure

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Npgsql;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AuthService.Infrastructure.Persistence;

public class DatabaseConnectionHealthCheck : IHealthCheck
{
    private readonly string _connectionString;
    private readonly ILogger<DatabaseConnectionHealthCheck> _logger;
    private readonly int _maxRetries = 3;
    private readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(2);

    public DatabaseConnectionHealthCheck(
        IDatabaseConnectionManager connectionManager,
        ILogger<DatabaseConnectionHealthCheck> logger)
    {
        _connectionString = connectionManager.BuildOptimizedConnectionString();
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var attempt = 0;
        Exception? lastException = null;

        while (attempt < _maxRetries)
        {
            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                await connection.OpenAsync(cancellationToken);

                // Test with a simple query to ensure connection is fully functional
                using var command = new NpgsqlCommand("SELECT 1", connection);
                var result = await command.ExecuteScalarAsync(cancellationToken);

                if (result != null)
                {
                    _logger.LogDebug("Database health check passed on attempt {Attempt}", attempt + 1);
                    return HealthCheckResult.Healthy("Database connection is healthy");
                }
            }
            catch (Exception ex)
            {
                lastException = ex;
                attempt++;
                _logger.LogWarning(ex, "Database health check attempt {Attempt} failed", attempt);

                if (attempt < _maxRetries)
                {
                    await Task.Delay(_retryDelay, cancellationToken);
                }
            }
        }

        _logger.LogError(lastException, "Database health check failed after {MaxRetries} attempts", _maxRetries);
        return HealthCheckResult.Unhealthy(
            $"Database connection failed after {_maxRetries} attempts",
            lastException);
    }
}
