// File: ActivityService.Application/Common/DatabaseSettings.cs
// Purpose: Strongly-typed connection resilience settings. All values come from ENV.

namespace ActivityService.Application.Common;

public sealed class DatabaseSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public int MaxPoolSize { get; set; } = 10;
    public int MinPoolSize { get; set; } = 2;
    public int ConnectionIdleLifetimeSeconds { get; set; } = 300;
    public int ConnectionTimeoutSeconds { get; set; } = 15;
    public int CommandTimeoutSeconds { get; set; } = 30;
    public int StartupMaxRetries { get; set; } = 10;
    public double StartupBaseDelaySeconds { get; set; } = 2.0;
    public double StartupMaxDelaySeconds { get; set; } = 30.0;
    public int EfMaxRetryCount { get; set; } = 5;
    public int EfMaxRetryDelaySeconds { get; set; } = 10;
}
