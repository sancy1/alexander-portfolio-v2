using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;

namespace LandingPageService.Infrastructure.Caching;

public interface IRedisStartupVerifier
{
    Task<bool> VerifyAsync(IDistributedCache? cache, CancellationToken ct = default);
}
