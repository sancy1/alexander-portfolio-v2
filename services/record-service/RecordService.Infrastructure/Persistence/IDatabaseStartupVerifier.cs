// filepath: RecordService.Infrastructure/Persistence/IDatabaseStartupVerifier.cs
using System.Threading;
using System.Threading.Tasks;

namespace RecordService.Infrastructure.Persistence;

public interface IDatabaseStartupVerifier
{
    Task<bool> VerifyAsync(CancellationToken cancellationToken = default);
}
