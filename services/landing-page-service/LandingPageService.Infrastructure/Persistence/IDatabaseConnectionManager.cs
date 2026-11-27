// filepath: LandingPageService.Infrastructure/Persistence/IDatabaseConnectionManager.cs
namespace LandingPageService.Infrastructure.Persistence;

public interface IDatabaseConnectionManager
{
    string BuildOptimizedConnectionString();
    string DetectedProfile { get; }
}
