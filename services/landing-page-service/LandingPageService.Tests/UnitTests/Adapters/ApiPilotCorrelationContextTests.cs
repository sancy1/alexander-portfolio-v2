// filepath: LandingPageService.Tests/UnitTests/Adapters/ApiPilotCorrelationContextTests.cs
// layer:    Tests / UnitTests / Adapters
// purpose:  Unit tests for ApiPilotCorrelationContext

using ApiPilot.Core.Metadata;
using FluentAssertions;
using LandingPageService.API.Adapters;
using Moq;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Adapters;

/// <summary>Unit tests for ApiPilotCorrelationContext.</summary>
public sealed class ApiPilotCorrelationContextTests
{
    private readonly Mock<ICorrelationIdAccessor> _mockAccessor;
    private readonly ApiPilotCorrelationContext _context;

    public ApiPilotCorrelationContextTests()
    {
        _mockAccessor = new Mock<ICorrelationIdAccessor>();
        _context = new ApiPilotCorrelationContext(_mockAccessor.Object);
    }

    [Fact]
    public void ApiPilotCorrelationContext_CanBeCreated()
    {
        // Assert
        _context.Should().NotBeNull();
    }

    [Fact]
    public void CurrentId_ReturnsNull_WhenNoCorrelationId()
    {
        // Arrange
        _mockAccessor.Setup(x => x.RequestId).Returns((string?)null);

        // Act
        var result = _context.CurrentId;

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void CurrentId_ReturnsCorrelationId_WhenAvailable()
    {
        // Arrange
        var correlationId = Guid.NewGuid().ToString();
        _mockAccessor.Setup(x => x.RequestId).Returns(correlationId);

        // Act
        var result = _context.CurrentId;

        // Assert
        result.Should().Be(correlationId);
    }

    [Fact]
    public void CurrentId_ReturnsEmptyString_WhenEmpty()
    {
        // Arrange
        _mockAccessor.Setup(x => x.RequestId).Returns(string.Empty);

        // Act
        var result = _context.CurrentId;

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void CurrentId_CanBeCalledMultipleTimes()
    {
        // Arrange
        var correlationId = Guid.NewGuid().ToString();
        _mockAccessor.Setup(x => x.RequestId).Returns(correlationId);

        // Act
        var result1 = _context.CurrentId;
        var result2 = _context.CurrentId;

        // Assert
        result1.Should().Be(result2);
        result1.Should().Be(correlationId);
    }
}
