// filepath: RiskService.Infrastructure/Persistence/IDatabaseConnectionManager.cs
namespace RiskService.Infrastructure.Persistence;

public interface IDatabaseConnectionManager
{
    string BuildOptimizedConnectionString();
    string DetectedProfile { get; }
}
