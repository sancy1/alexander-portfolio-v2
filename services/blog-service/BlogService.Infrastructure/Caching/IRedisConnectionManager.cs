// filepath: BlogService.Infrastructure/Caching/IRedisConnectionManager.cs
using StackExchange.Redis;

namespace BlogService.Infrastructure.Caching;

public interface IRedisConnectionManager
{
    ConfigurationOptions? BuildConfiguration();
    bool IsConfigured { get; }
}
