// filepath: LandingPageService.Tests/UnitTests/Infrastructure/RedisConnectionManagerTests.cs
// layer:    Tests / UnitTests / Infrastructure
// purpose:  Unit tests for RedisConnectionManager

using FluentAssertions;
using LandingPageService.Infrastructure.Caching;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Infrastructure;

/// <summary>Unit tests for RedisConnectionManager.</summary>
public sealed class RedisConnectionManagerTests
{
    private readonly Mock<ILogger<RedisConnectionManager>> _mockLogger;
    private readonly RedisConnectionManager _manager;

    public RedisConnectionManagerTests()
    {
        _mockLogger = new Mock<ILogger<RedisConnectionManager>>();
        _manager = new RedisConnectionManager(_mockLogger.Object);
    }

    [Fact]
    public void RedisConnectionManager_CanBeCreated()
    {
        // Assert
        _manager.Should().NotBeNull();
    }

    [Fact]
    public void RedisConnectionManager_ImplementsInterface()
    {
        // Assert
        _manager.Should().BeAssignableTo<IRedisConnectionManager>();
    }
}
