// File: ActivityService.Infrastructure/Caching/RedisConnectionManager.cs
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace ActivityService.Infrastructure.Caching;

public sealed class RedisConnectionManager : IRedisConnectionManager
{
    private readonly ILogger<RedisConnectionManager> _logger;
    public bool IsConfigured { get; }

    public RedisConnectionManager(ILogger<RedisConnectionManager> logger)
    {
        _logger = logger;
        IsConfigured = !string.IsNullOrWhiteSpace(Env("REDIS_HOST"))
                    && !string.IsNullOrWhiteSpace(Env("REDIS_PASSWORD"));
    }

    public ConfigurationOptions? BuildConfiguration()
    {
        if (!IsConfigured)
        {
            _logger.LogWarning("Redis is not configured. Set REDIS_HOST and REDIS_PASSWORD in .env.");
            return null;
        }

        var host = Env("REDIS_HOST")!;
        var port = int.Parse(Env("REDIS_PORT") ?? "6379");
        var password = Env("REDIS_PASSWORD")!;
        var user = Env("REDIS_USER") ?? "default";

        _logger.LogInformation("Redis configured: {Host}:{Port}", host, port);

        var cfg = new ConfigurationOptions
        {
            AbortOnConnectFail   = false,
            ConnectTimeout       = 15000,
            SyncTimeout          = 15000,
            AsyncTimeout         = 15000,
            Ssl                  = true,
            SslHost              = host,
            Password             = password,
            User                 = user,
            ConnectRetry         = 3,
            ReconnectRetryPolicy = new ExponentialRetry(2000),
            KeepAlive            = 60,
        };
        cfg.EndPoints.Add(host, port);

        cfg.CertificateValidation += (_, _, _, errors) =>
        {
            // F-07: strict validation — reject any certificate error (no MITM).
            if (errors != System.Net.Security.SslPolicyErrors.None)
            {
                _logger.LogWarning("Redis SSL certificate validation failed: {Errors}", errors);
                return false;
            }
            return true;
        };

        return cfg;
    }

    private static string? Env(string key) => Environment.GetEnvironmentVariable(key);
}
