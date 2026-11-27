// filepath: LandingPageService.Infrastructure/Caching/IRedisConnectionManager.cs
using StackExchange.Redis;

namespace LandingPageService.Infrastructure.Caching;

public interface IRedisConnectionManager
{
    ConfigurationOptions? BuildConfiguration();
    bool IsConfigured { get; }
}
