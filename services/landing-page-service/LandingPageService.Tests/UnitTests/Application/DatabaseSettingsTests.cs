// filepath: LandingPageService.Tests/UnitTests/Application/DatabaseSettingsTests.cs
// layer:    Tests / UnitTests / Application
// purpose:  Unit tests for DatabaseSettings

using FluentAssertions;
using LandingPageService.Application.Common;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Application;

/// <summary>Unit tests for DatabaseSettings configuration.</summary>
public sealed class DatabaseSettingsTests
{
    [Fact]
    public void DatabaseSettings_CanBeCreated_WithDefaultValues()
    {
        // Arrange & Act
        var settings = new DatabaseSettings();

        // Assert
        settings.ConnectionString.Should().BeEmpty();
        settings.MaxPoolSize.Should().Be(10);
        settings.MinPoolSize.Should().Be(2);
        settings.ConnectionIdleLifetimeSeconds.Should().Be(300);
        settings.ConnectionTimeoutSeconds.Should().Be(15);
        settings.CommandTimeoutSeconds.Should().Be(30);
        settings.StartupMaxRetries.Should().Be(10);
        settings.StartupBaseDelaySeconds.Should().Be(2.0);
        settings.StartupMaxDelaySeconds.Should().Be(30.0);
        settings.EfMaxRetryCount.Should().Be(5);
        settings.EfMaxRetryDelaySeconds.Should().Be(10);
    }

    [Fact]
    public void DatabaseSettings_CanBeCreated_WithCustomValues()
    {
        // Arrange
        var settings = new DatabaseSettings
        {
            ConnectionString = "Host=localhost;Database=test;Username=user;Password=pass",
            MaxPoolSize = 20,
            MinPoolSize = 5,
            ConnectionTimeoutSeconds = 30,
            CommandTimeoutSeconds = 60
        };

        // Assert
        settings.ConnectionString.Should().Contain("Host=localhost");
        settings.MaxPoolSize.Should().Be(20);
        settings.MinPoolSize.Should().Be(5);
        settings.ConnectionTimeoutSeconds.Should().Be(30);
        settings.CommandTimeoutSeconds.Should().Be(60);
    }

    [Fact]
    public void DatabaseSettings_PoolSizes_AreReasonable()
    {
        // Arrange
        var settings = new DatabaseSettings();

        // Assert
        settings.MaxPoolSize.Should().BeGreaterThan(settings.MinPoolSize);
        settings.MaxPoolSize.Should().BeLessThanOrEqualTo(100);
        settings.MinPoolSize.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public void DatabaseSettings_Timeouts_ArePositive()
    {
        // Arrange
        var settings = new DatabaseSettings();

        // Assert
        settings.ConnectionTimeoutSeconds.Should().BeGreaterThan(0);
        settings.CommandTimeoutSeconds.Should().BeGreaterThan(0);
        settings.ConnectionIdleLifetimeSeconds.Should().BeGreaterThan(0);
    }

    [Fact]
    public void DatabaseSettings_RetrySettings_AreReasonable()
    {
        // Arrange
        var settings = new DatabaseSettings();

        // Assert
        settings.StartupMaxRetries.Should().BeGreaterThan(0);
        settings.StartupBaseDelaySeconds.Should().BeGreaterThan(0);
        settings.StartupMaxDelaySeconds.Should().BeGreaterThan(settings.StartupBaseDelaySeconds);
        settings.EfMaxRetryCount.Should().BeGreaterThan(0);
        settings.EfMaxRetryDelaySeconds.Should().BeGreaterThan(0);
    }
}
