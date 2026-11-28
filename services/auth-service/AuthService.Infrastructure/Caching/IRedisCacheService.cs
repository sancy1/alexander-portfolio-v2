// File: AuthService.Infrastructure/Caching/IRedisCacheService.cs
namespace AuthService.Infrastructure.Caching;

public interface IRedisCacheService
{
    Task<T?> GetAsync<T>(string key);

    /// <summary>
    /// Like <see cref="GetAsync{T}"/> but propagates backend failures instead of
    /// swallowing them — for security checks that must fail closed.
    /// </summary>
    Task<T?> GetStrictAsync<T>(string key);

    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null);
    Task RemoveAsync(string key);
}