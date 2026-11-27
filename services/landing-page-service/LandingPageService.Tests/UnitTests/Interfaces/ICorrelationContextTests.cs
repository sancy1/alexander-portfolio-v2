// filepath: LandingPageService.Tests/UnitTests/Interfaces/ICorrelationContextTests.cs
// layer:    Tests / UnitTests / Interfaces
// purpose:  Unit tests for ICorrelationContext interface

using FluentAssertions;
using LandingPageService.Application.Interfaces;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Interfaces;

/// <summary>Unit tests for ICorrelationContext interface behavior.</summary>
public sealed class ICorrelationContextTests
{
    private sealed class TestCorrelationContext : ICorrelationContext
    {
        public string? CurrentId { get; set; }
    }

    [Fact]
    public void ICorrelationContext_CurrentId_CanBeNull()
    {
        // Arrange
        var context = new TestCorrelationContext { CurrentId = null };

        // Assert
        context.CurrentId.Should().BeNull();
    }

    [Fact]
    public void ICorrelationContext_CurrentId_CanBeSet()
    {
        // Arrange
        var correlationId = Guid.NewGuid().ToString();
        var context = new TestCorrelationContext { CurrentId = correlationId };

        // Assert
        context.CurrentId.Should().Be(correlationId);
    }

    [Fact]
    public void ICorrelationContext_CurrentId_CanBeEmpty()
    {
        // Arrange
        var context = new TestCorrelationContext { CurrentId = string.Empty };

        // Assert
        context.CurrentId.Should().BeEmpty();
    }

    [Fact]
    public void ICorrelationContext_CurrentId_CanBeWhitespace()
    {
        // Arrange
        var context = new TestCorrelationContext { CurrentId = "   " };

        // Assert
        context.CurrentId.Should().Be("   ");
    }
}
