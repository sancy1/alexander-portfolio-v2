// File: ProjectService.Application/Interfaces/IRateLimiter.cs
// Purpose: Rate-limit check contract (S04). Implementations may be Redis-backed
//          (blog:ratelimit:* keys) with an in-memory fallback.
// Layer: Application

namespace ProjectService.Application.Interfaces;

public interface IRateLimiter
{
    /// <summary>
    /// Returns true when the request is allowed, false when the limit is exceeded.
    /// </summary>
    /// <param name="scope">Limiter scope, e.g. "ip", "user", "endpoint".</param>
    /// <param name="key">Scope key, e.g. client IP or user id.</param>
    /// <param name="maxRequests">Maximum requests allowed in the window.</param>
    /// <param name="window">Sliding window length.</param>
    Task<bool> TryAcquireAsync(string scope, string key, int maxRequests, TimeSpan window, CancellationToken ct = default);
}
