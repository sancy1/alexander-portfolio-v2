// filepath: RecordService.Infrastructure/Persistence/IDatabaseConnectionManager.cs
namespace RecordService.Infrastructure.Persistence;

public interface IDatabaseConnectionManager
{
    string BuildOptimizedConnectionString();
    string DetectedProfile { get; }
}
