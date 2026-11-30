// File: ActivityService.Infrastructure/Security/RedisRateLimiter.cs
// Purpose: Distributed sliding-window rate limiter using Redis sorted sets.
//          Falls back to in-memory sliding window on Redis failure.

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace ActivityService.Infrastructure.Security;

/// <summary>
/// Redis-backed sliding-window rate limiter. Uses a sorted set per key with
/// timestamps as scores; trims expired entries and counts remaining.
/// Falls back to in-memory when Redis is unavailable.
/// </summary>
public sealed class RedisRateLimiter : ActivityService.Application.Interfaces.IRateLimiter
{
    private const string KeyPrefix = "activity:ratelimit:";

    private readonly IConnectionMultiplexer? _redis;
    private readonly ILogger<RedisRateLimiter> _logger;

    // In-memory fallback: key -> queue of request timestamps.
    private static readonly ConcurrentDictionary<string, Queue<DateTime>> _memory = new();
    private static readonly object _memoryLock = new();

    public RedisRateLimiter(IConnectionMultiplexer? redis, ILogger<RedisRateLimiter> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    public async Task<bool> TryAcquireAsync(
        string scope, string key, int maxRequests, TimeSpan window, CancellationToken ct = default)
    {
        var fullKey = $"{KeyPrefix}{scope}:{key}";

        if (_redis is not null)
        {
            try
            {
                return await TryAcquireRedisAsync(fullKey, maxRequests, window, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis rate limiter failed; falling back to in-memory.");
            }
        }

        return TryAcquireMemory(fullKey, maxRequests, window);
    }

    private async Task<bool> TryAcquireRedisAsync(string key, int maxRequests, TimeSpan window, CancellationToken ct)
    {
        var db = _redis!.GetDatabase();
        var now = DateTimeOffset.UtcNow;
        var windowStart = now - window;

        // Lua script: trim old entries, count, add if under limit.
        var script = @"
            redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', ARGV[1])
            local count = redis.call('ZCARD', KEYS[1])
            if count < tonumber(ARGV[2]) then
                redis.call('ZADD', KEYS[1], ARGV[3], ARGV[4])
                redis.call('PEXPIRE', KEYS[1], ARGV[5])
                return 1
            end
            return 0";

        var result = await db.ScriptEvaluateAsync(
            script,
            new RedisKey[] { key },
            new RedisValue[]
            {
                windowStart.ToUnixTimeMilliseconds(),
                maxRequests,
                now.ToUnixTimeMilliseconds(),
                Guid.NewGuid().ToString("N"),
                (long)window.TotalMilliseconds
            });

        return (long)result == 1;
    }

    private static bool TryAcquireMemory(string key, int maxRequests, TimeSpan window)
    {
        var now = DateTime.UtcNow;
        var windowStart = now - window;

        lock (_memoryLock)
        {
            if (!_memory.TryGetValue(key, out var queue))
            {
                queue = new Queue<DateTime>();
                _memory[key] = queue;
            }

            while (queue.Count > 0 && queue.Peek() < windowStart)
            {
                queue.Dequeue();
            }

            // Evict fully-expired buckets so the map cannot grow unboundedly.
            if (queue.Count == 0)
            {
                _memory.TryRemove(key, out _);
                queue = new Queue<DateTime>();
                _memory[key] = queue;
            }

            if (queue.Count >= maxRequests)
            {
                return false;
            }

            queue.Enqueue(now);
            return true;
        }
    }
}
