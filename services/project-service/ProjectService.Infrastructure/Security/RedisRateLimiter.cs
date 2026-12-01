// File: ProjectService.Infrastructure/Security/RedisRateLimiter.cs
// Purpose: Redis sliding-window rate limiter using blog:ratelimit:* sorted-set keys (S04).
//          Falls back to an in-memory sliding window when Redis is unavailable.
// Layer: Infrastructure

using System.Collections.Concurrent;
using ProjectService.Application.Interfaces;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace ProjectService.Infrastructure.Security;

/// <summary>
/// Distributed sliding-window counter backed by Redis sorted sets.
/// Keys: blog:ratelimit:{scope}:{key} — members are request timestamps (Unix ms),
/// scores are the same timestamps. Entries older than the window are trimmed.
/// Fail-open on Redis errors (availability over strictness for public reads);
/// falls back to the in-memory limiter so limits still apply per instance.
/// </summary>
public sealed class RedisRateLimiter : IRateLimiter
{
    private const string KeyPrefix = "blog:ratelimit:";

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
        if (_redis is null)
        {
            return TryAcquireMemory(scope, key, maxRequests, window);
        }

        try
        {
            var db = _redis.GetDatabase();
            var redisKey = KeyPrefix + scope + ":" + key;
            var now = DateTimeOffset.UtcNow;
            var nowMs = now.ToUnixTimeMilliseconds();
            var windowStartMs = now.Subtract(window).ToUnixTimeMilliseconds();
            var member = Guid.NewGuid().ToString("N");

            // Trim expired entries, count, add current request, refresh TTL — one round trip.
            var results = await db.ScriptEvaluateAsync(
                """
                redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', ARGV[1])
                local count = redis.call('ZCARD', KEYS[1])
                if count < tonumber(ARGV[3]) then
                    redis.call('ZADD', KEYS[1], ARGV[2], ARGV[4])
                    redis.call('PEXPIRE', KEYS[1], ARGV[5])
                    return 1
                end
                return 0
                """,
                new RedisKey[] { redisKey },
                new RedisValue[]
                {
                    windowStartMs,           // ARGV[1] trim before
                    nowMs,                   // ARGV[2] score/member timestamp
                    maxRequests,             // ARGV[3] limit
                    member,                  // ARGV[4] unique member
                    (long)window.TotalMilliseconds + 5000 // ARGV[5] TTL
                }).WaitAsync(ct);

            return (long)results == 1;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Redis rate limiter unavailable; falling back to in-memory for {Scope}:{Key}", scope, key);
            return TryAcquireMemory(scope, key, maxRequests, window);
        }
    }

    private static bool TryAcquireMemory(string scope, string key, int maxRequests, TimeSpan window)
    {
        var dictKey = scope + "|" + key;
        var now = DateTime.UtcNow;
        var windowStart = now - window;

        lock (_memoryLock)
        {
            if (!_memory.TryGetValue(dictKey, out var queue))
            {
                queue = new Queue<DateTime>();
                _memory[dictKey] = queue;
            }

            while (queue.Count > 0 && queue.Peek() < windowStart)
            {
                queue.Dequeue();
            }

            // Evict fully-expired buckets so the map cannot grow unboundedly (F-07).
            if (queue.Count == 0)
            {
                _memory.TryRemove(dictKey, out _);
                queue = new Queue<DateTime>();
                _memory[dictKey] = queue;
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
