// File: ActivityService.Application/Interfaces/IRateLimiter.cs
// Purpose: Rate-limit check contract. Redis-backed with in-memory fallback.

namespace ActivityService.Application.Interfaces;

public interface IRateLimiter
{
    Task<bool> TryAcquireAsync(string scope, string key, int maxRequests, TimeSpan window, CancellationToken ct = default);
}
