// filepath: ProjectService.Infrastructure/Persistence/IDatabaseConnectionManager.cs
namespace ProjectService.Infrastructure.Persistence;

public interface IDatabaseConnectionManager
{
    string BuildOptimizedConnectionString();
    string DetectedProfile { get; }
}
