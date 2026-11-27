// filepath: LandingPageService.Infrastructure/Persistence/DatabaseConnectionManager.cs
// Purpose: Builds a pooled, resilient Npgsql connection string from DATABASE_URL.
// Accepts both URL form (postgresql://user:pass@host/db?opts) and key=value form.
// Interface: see IDatabaseConnectionManager.cs

using LandingPageService.Application.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace LandingPageService.Infrastructure.Persistence;

public sealed class DatabaseConnectionManager : IDatabaseConnectionManager
{
    private readonly DatabaseSettings _settings;
    private readonly ILogger<DatabaseConnectionManager> _logger;

    public string DetectedProfile { get; private set; } = "Unknown";

    public DatabaseConnectionManager(
        IOptions<DatabaseSettings> settings,
        ILogger<DatabaseConnectionManager> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public string BuildOptimizedConnectionString()
    {
        var raw = _settings.ConnectionString;
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException("DatabaseSettings.ConnectionString is empty.");

        DetectedProfile = DetectProfile(raw);
        _logger.LogInformation("Detected database profile: {Profile}", DetectedProfile);

        // Npgsql's builder does NOT accept URL form (postgresql://...).
        // Parse the URL first, then tune pool + SSL settings.
        var csb = IsUrlForm(raw) ? BuildFromUrl(raw) : new NpgsqlConnectionStringBuilder(raw);

        // Pool tuning defaults applied from DatabaseSettings
        csb.MaxPoolSize            = _settings.MaxPoolSize;
        csb.MinPoolSize            = _settings.MinPoolSize;
        csb.ConnectionIdleLifetime = _settings.ConnectionIdleLifetimeSeconds;
        csb.Timeout                = _settings.ConnectionTimeoutSeconds;
        csb.CommandTimeout         = _settings.CommandTimeoutSeconds;
        csb.NoResetOnClose         = false;
        csb.Multiplexing           = false;

        // Resolve every query in landing_page first; public is fallback for builtins like gen_random_uuid()
        csb.SearchPath = "landing_page,public";

        if (DetectedProfile == "ServerlessPooler")
        {
            csb.SslMode = SslMode.Require;
        }
        else if (csb.SslMode == SslMode.Disable)
        {
            csb.SslMode = SslMode.Prefer;
        }

        _logger.LogInformation(
            "Database connection string built for profile: {Profile} (MaxPool={MaxPool}, MinPool={MinPool}, IdleLifetime={Idle}s)",
            DetectedProfile, csb.MaxPoolSize, csb.MinPoolSize, csb.ConnectionIdleLifetime);

        return csb.ConnectionString;
    }

    private static bool IsUrlForm(string raw) =>
        raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
        raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase);

    private static NpgsqlConnectionStringBuilder BuildFromUrl(string raw)
    {
        var uri = new Uri(raw, UriKind.Absolute);
        
        var csb = new NpgsqlConnectionStringBuilder
        {
            Host     = uri.Host,
            Port     = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var userInfoParts = uri.UserInfo.Split(':', 2);
            csb.Username = Uri.UnescapeDataString(userInfoParts[0]);
            if (userInfoParts.Length > 1)
            {
                csb.Password = Uri.UnescapeDataString(userInfoParts[1]);
            }
        }

        // Apply query-string parameters (sslmode, application_name, timeout, etc.)
        if (!string.IsNullOrEmpty(uri.Query))
        {
            var query = uri.Query.TrimStart('?');
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=', 2);
                if (kv.Length != 2) continue;

                var key   = Uri.UnescapeDataString(kv[0]).ToLowerInvariant();
                var value = Uri.UnescapeDataString(kv[1]);

                switch (key)
                {
                    case "sslmode":
                        csb.SslMode = value.ToLowerInvariant() switch
                        {
                            "disable"     => SslMode.Disable,
                            "allow"       => SslMode.Allow,
                            "prefer"      => SslMode.Prefer,
                            "require"     => SslMode.Require,
                            "verify-ca"   => SslMode.VerifyCA,
                            "verify-full" => SslMode.VerifyFull,
                            _             => SslMode.Prefer,
                        };
                        break;

                    case "application_name":
                        csb.ApplicationName = value;
                        break;

                    case "timeout":
                    case "connect_timeout":
                        if (int.TryParse(value, out var t)) csb.Timeout = t;
                        break;
                }
            }
        }

        return csb;
    }

    private static string DetectProfile(string connectionString)
    {
        if (connectionString.Contains("-pooler", StringComparison.OrdinalIgnoreCase))
            return "ServerlessPooler";
        if (connectionString.Contains("neon.tech", StringComparison.OrdinalIgnoreCase))
            return "ServerlessDirect";
        return "Standard";
    }
}
