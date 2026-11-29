// filepath: RiskService.Infrastructure/Caching/IRedisConnectionManager.cs
using StackExchange.Redis;

namespace RiskService.Infrastructure.Caching;

public interface IRedisConnectionManager
{
    ConfigurationOptions? BuildConfiguration();
    bool IsConfigured { get; }
}
