// filepath: RecordService.Infrastructure/Caching/IRedisConnectionManager.cs
using StackExchange.Redis;

namespace RecordService.Infrastructure.Caching;

public interface IRedisConnectionManager
{
    ConfigurationOptions? BuildConfiguration();
    bool IsConfigured { get; }
}
