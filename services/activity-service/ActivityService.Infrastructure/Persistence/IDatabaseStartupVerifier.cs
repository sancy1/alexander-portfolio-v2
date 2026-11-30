// File: ActivityService.Infrastructure/Persistence/IDatabaseStartupVerifier.cs
using System.Threading;
using System.Threading.Tasks;

namespace ActivityService.Infrastructure.Persistence;

public interface IDatabaseStartupVerifier
{
    Task<bool> VerifyAsync(CancellationToken cancellationToken = default);
}
