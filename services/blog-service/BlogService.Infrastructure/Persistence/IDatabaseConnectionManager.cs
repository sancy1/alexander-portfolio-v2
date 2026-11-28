// filepath: BlogService.Infrastructure/Persistence/IDatabaseConnectionManager.cs
namespace BlogService.Infrastructure.Persistence;

public interface IDatabaseConnectionManager
{
    string BuildOptimizedConnectionString();
    string DetectedProfile { get; }
}
