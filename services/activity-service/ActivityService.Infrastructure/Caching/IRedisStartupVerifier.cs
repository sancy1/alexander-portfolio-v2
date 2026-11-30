// File: ActivityService.Infrastructure/Caching/IRedisStartupVerifier.cs
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;

namespace ActivityService.Infrastructure.Caching;

public interface IRedisStartupVerifier
{
    Task<bool> VerifyAsync(IDistributedCache? cache, CancellationToken ct = default);
}
