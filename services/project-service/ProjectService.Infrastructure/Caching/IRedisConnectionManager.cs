// filepath: ProjectService.Infrastructure/Caching/IRedisConnectionManager.cs
using StackExchange.Redis;

namespace ProjectService.Infrastructure.Caching;

public interface IRedisConnectionManager
{
    ConfigurationOptions? BuildConfiguration();
    bool IsConfigured { get; }
}
