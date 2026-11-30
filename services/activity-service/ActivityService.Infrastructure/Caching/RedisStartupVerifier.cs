// File: ActivityService.Infrastructure/Caching/RedisStartupVerifier.cs
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace ActivityService.Infrastructure.Caching;

public sealed class RedisStartupVerifier : IRedisStartupVerifier
{
    private const int MaxAttempts = 5;
    private const double BaseDelaySeconds = 1.0;
    private const double MaxDelaySeconds = 15.0;

    private readonly ILogger<RedisStartupVerifier> _logger;

    public RedisStartupVerifier(ILogger<RedisStartupVerifier> logger)
    {
        _logger = logger;
    }

    public async Task<bool> VerifyAsync(IDistributedCache? cache, CancellationToken ct = default)
    {
        if (cache is null)
        {
            _logger.LogWarning("Redis not configured - skipping startup verification.");
            return false;
        }

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                const string key = "startup:ping";
                await cache.SetStringAsync(key, "pong", new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30)
                }, ct);

                var value = await cache.GetStringAsync(key, ct);

                if (value == "pong")
                {
                    _logger.LogInformation(
                        "Redis connected and working (attempt {Attempt})", attempt);
                    return true;
                }

                _logger.LogWarning(
                    "Redis SET/GET round-trip returned '{Value}' - continuing", value);
            }
            catch (Exception ex) when (attempt < MaxAttempts)
            {
                var delay = CalculateBackoff(attempt);
                _logger.LogWarning(ex,
                    "Redis ping attempt {Attempt}/{Max} failed - retrying in {Delay:F1}s",
                    attempt, MaxAttempts, delay.TotalSeconds);
                await Task.Delay(delay, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Redis unreachable after {Max} attempts - cache disabled.", MaxAttempts);
                return false;
            }
        }

        return false;
    }

    private static TimeSpan CalculateBackoff(int attempt)
    {
        var exponential = BaseDelaySeconds * Math.Pow(2, attempt - 1);
        var capped = Math.Min(exponential, MaxDelaySeconds);
        var jitter = Random.Shared.NextDouble() * 0.3 * BaseDelaySeconds;
        return TimeSpan.FromSeconds(capped + jitter);
    }
}
