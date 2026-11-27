// filepath: LandingPageService.Infrastructure/Persistence/DatabaseStartupVerifier.cs
using System;
using System.Threading;
using System.Threading.Tasks;
using LandingPageService.Application.Common;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Portfolio.Resilience.Abstractions;
using Portfolio.Resilience.Errors;

namespace LandingPageService.Infrastructure.Persistence;

public sealed class DatabaseStartupVerifier : IDatabaseStartupVerifier
{
    private readonly DatabaseSettings _settings;
    private readonly IDatabaseConnectionManager _connectionManager;
    private readonly IResilienceExecutor _resilienceExecutor;
    private readonly ILogger<DatabaseStartupVerifier> _logger;
    private readonly IHostEnvironment _environment;

    public DatabaseStartupVerifier(
        IOptions<DatabaseSettings> settings,
        IDatabaseConnectionManager connectionManager,
        IResilienceExecutor resilienceExecutor,
        ILogger<DatabaseStartupVerifier> logger,
        IHostEnvironment environment)
    {
        _settings = settings.Value;
        _connectionManager = connectionManager;
        _resilienceExecutor = resilienceExecutor;
        _logger = logger;
        _environment = environment;
    }

    public async Task<bool> VerifyAsync(CancellationToken cancellationToken = default)
    {
        var cs = _connectionManager.BuildOptimizedConnectionString();

        try
        {
            var ok = await _resilienceExecutor.ExecuteAsync<bool>(
                "neon-database",
                async ct =>
                {
                    await using var conn = new NpgsqlConnection(cs);
                    await conn.OpenAsync(ct);

                    await using var cmd = conn.CreateCommand();
                    cmd.CommandText = "SELECT 1";
                    cmd.CommandTimeout = _settings.CommandTimeoutSeconds;

                    var result = await cmd.ExecuteScalarAsync(ct);
                    return result?.ToString() == "1";
                },
                fallback: null,
                idempotencyKey: null,
                timeBudgetMs: null,
                ct: cancellationToken);

            if (ok)
            {
                _logger.LogInformation(
                    "Database connected successfully (profile: {Profile})",
                    _connectionManager.DetectedProfile);
                return true;
            }

            _logger.LogWarning(
                "Database verification returned false (profile: {Profile})",
                _connectionManager.DetectedProfile);
            return false;
        }
        catch (ResilienceException ex)
        {
            _logger.LogCritical(ex,
                "Database unreachable after retries - aborting startup.");

            if (_environment.IsProduction())
                Environment.Exit(1);

            return false;
        }
    }
}
