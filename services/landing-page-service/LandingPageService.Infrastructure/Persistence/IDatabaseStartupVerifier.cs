// filepath: LandingPageService.Infrastructure/Persistence/IDatabaseStartupVerifier.cs
using System.Threading;
using System.Threading.Tasks;

namespace LandingPageService.Infrastructure.Persistence;

public interface IDatabaseStartupVerifier
{
    Task<bool> VerifyAsync(CancellationToken cancellationToken = default);
}
