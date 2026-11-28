// filepath: BlogService.Infrastructure/Persistence/IDatabaseStartupVerifier.cs
using System.Threading;
using System.Threading.Tasks;

namespace BlogService.Infrastructure.Persistence;

public interface IDatabaseStartupVerifier
{
    Task<bool> VerifyAsync(CancellationToken cancellationToken = default);
}
