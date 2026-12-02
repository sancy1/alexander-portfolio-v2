// filepath: ProjectService.Infrastructure/Caching/RedisConnectionManager.cs
using System;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace ProjectService.Infrastructure.Caching;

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

        // Strict SSL certificate validation by default. Set REDIS_ALLOW_INSECURE_SSL=true
        // only for local development with self-signed certificates. Never set in production.
        var allowInsecureSsl = string.Equals(Env("REDIS_ALLOW_INSECURE_SSL"), "true", StringComparison.OrdinalIgnoreCase);
        if (allowInsecureSsl)
        {
            _logger.LogWarning("REDIS_ALLOW_INSECURE_SSL=true — SSL certificate validation is DISABLED. Do not use in production.");
        }

        cfg.CertificateValidation += (_, _, _, errors) =>
        {
            if (errors == System.Net.Security.SslPolicyErrors.None) return true;
            if (allowInsecureSsl)
            {
                _logger.LogWarning("Redis SSL certificate error accepted (insecure mode): {Errors}", errors);
                return true;
            }
            _logger.LogError("Redis SSL certificate validation failed: {Errors}", errors);
            return false;
        };

        return cfg;
    }

    private static string? Env(string key) => Environment.GetEnvironmentVariable(key);
}
