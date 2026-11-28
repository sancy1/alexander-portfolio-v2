// File: AuthService.Infrastructure/Security/LoginLockoutService.cs
// Purpose: Redis-backed per-account login lockout (5 failures -> 15 min lock)
// Layer: Infrastructure

using AuthService.Application.Interfaces.Security;
using AuthService.Infrastructure.Caching;
using Microsoft.Extensions.Logging;

namespace AuthService.Infrastructure.Security;

public class LoginLockoutService : ILoginLockoutService
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    private readonly IRedisCacheService _redis;
    private readonly ILogger<LoginLockoutService> _logger;

    public LoginLockoutService(IRedisCacheService redis, ILogger<LoginLockoutService> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    private static string FailKey(string accountKey) => $"lockout:fail:{accountKey}";
    private static string LockKey(string accountKey) => $"lockout:locked:{accountKey}";

    public async Task<bool> IsLockedAsync(string accountKey)
    {
        try
        {
            var locked = await _redis.GetAsync<string>(LockKey(accountKey));
            return locked != null;
        }
        catch (Exception ex)
        {
            // Fail open on Redis outage — IP rate limiting still applies.
            _logger.LogError(ex, "Lockout check failed for {AccountKey}; allowing attempt", accountKey);
            return false;
        }
    }

    public async Task RecordFailureAsync(string accountKey)
    {
        try
        {
            var failKey = FailKey(accountKey);
            var count = await _redis.GetAsync<int>(failKey);
            count += 1;
            await _redis.SetAsync(failKey, count, Window);

            if (count >= MaxFailures)
            {
                await _redis.SetAsync(LockKey(accountKey), "locked", LockDuration);
                _logger.LogWarning("Account {AccountKey} locked out after {Count} failed logins", accountKey, count);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record login failure for {AccountKey}", accountKey);
        }
    }

    public async Task ResetAsync(string accountKey)
    {
        try
        {
            await _redis.RemoveAsync(FailKey(accountKey));
            await _redis.RemoveAsync(LockKey(accountKey));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reset lockout state for {AccountKey}", accountKey);
        }
    }
}
