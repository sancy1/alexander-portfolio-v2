// File: ActivityService.Infrastructure/Persistence/IDatabaseConnectionManager.cs
namespace ActivityService.Infrastructure.Persistence;

public interface IDatabaseConnectionManager
{
    string BuildOptimizedConnectionString();
    string DetectedProfile { get; }
}
