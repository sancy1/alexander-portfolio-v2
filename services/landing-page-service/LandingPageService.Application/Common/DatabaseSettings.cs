// filepath: LandingPageService.Application/Common/DatabaseSettings.cs
// Purpose: Strongly-typed connection resilience settings. All values come from ENV.

namespace LandingPageService.Application.Common;

public sealed class DatabaseSettings
{
    /// <summary>Full PostgreSQL connection string (from DATABASE_URL).</summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>Max connections in the pool (mirrors GORM SetMaxOpenConns).</summary>
    public int MaxPoolSize { get; set; } = 10;

    /// <summary>Warm connections kept ready (mirrors GORM SetMaxIdleConns).</summary>
    public int MinPoolSize { get; set; } = 2;

    /// <summary>Seconds an idle connection may live before being recycled
    /// (mirrors GORM SetConnMaxLifetime).</summary>
    public int ConnectionIdleLifetimeSeconds { get; set; } = 300;

    /// <summary>Connection timeout in seconds when opening a new socket.</summary>
    public int ConnectionTimeoutSeconds { get; set; } = 15;

    /// <summary>Per-query command timeout (seconds).</summary>
    public int CommandTimeoutSeconds { get; set; } = 30;

    /// <summary>Number of retry attempts during startup ping loop.</summary>
    public int StartupMaxRetries { get; set; } = 10;

    /// <summary>Base delay for exponential backoff (seconds).</summary>
    public double StartupBaseDelaySeconds { get; set; } = 2.0;

    /// <summary>Maximum delay between retries (seconds).</summary>
    public double StartupMaxDelaySeconds { get; set; } = 30.0;

    /// <summary>EF Core transient-fault retry count.</summary>
    public int EfMaxRetryCount { get; set; } = 5;

    /// <summary>EF Core max retry delay (seconds).</summary>
    public int EfMaxRetryDelaySeconds { get; set; } = 10;
}