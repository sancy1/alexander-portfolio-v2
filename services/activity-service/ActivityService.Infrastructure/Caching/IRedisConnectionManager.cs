// File: ActivityService.Infrastructure/Caching/IRedisConnectionManager.cs
namespace ActivityService.Infrastructure.Caching;

public interface IRedisConnectionManager
{
    bool IsConfigured { get; }
    StackExchange.Redis.ConfigurationOptions? BuildConfiguration();
}
