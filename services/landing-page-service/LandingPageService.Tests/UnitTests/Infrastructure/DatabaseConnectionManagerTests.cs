// filepath: LandingPageService.Tests/UnitTests/Infrastructure/DatabaseConnectionManagerTests.cs
// layer:    Tests / UnitTests / Infrastructure
// purpose:  Unit tests for DatabaseConnectionManager

using FluentAssertions;
using LandingPageService.Application.Common;
using LandingPageService.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Infrastructure;

/// <summary>Unit tests for DatabaseConnectionManager.</summary>
public sealed class DatabaseConnectionManagerTests
{
    private readonly Mock<ILogger<DatabaseConnectionManager>> _mockLogger;
    private readonly Mock<IOptions<DatabaseSettings>> _mockOptions;
    private readonly DatabaseConnectionManager _manager;

    public DatabaseConnectionManagerTests()
    {
        _mockLogger = new Mock<ILogger<DatabaseConnectionManager>>();
        _mockOptions = new Mock<IOptions<DatabaseSettings>>();
        _mockOptions.Setup(x => x.Value).Returns(new DatabaseSettings());
        
        _manager = new DatabaseConnectionManager(_mockOptions.Object, _mockLogger.Object);
    }

    [Fact]
    public void DatabaseConnectionManager_CanBeCreated()
    {
        // Assert
        _manager.Should().NotBeNull();
    }

    [Fact]
    public void DatabaseConnectionManager_ImplementsInterface()
    {
        // Assert
        _manager.Should().BeAssignableTo<IDatabaseConnectionManager>();
    }
}
