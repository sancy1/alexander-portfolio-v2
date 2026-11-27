// filepath: LandingPageService.Tests/UnitTests/Logging/SensitiveDataScrubberTests.cs
// layer:    Tests / UnitTests / Logging
// purpose:  Unit tests for SensitiveDataScrubber

using FluentAssertions;
using LandingPageService.Infrastructure.Logging;
using Portfolio.Resilience.Events;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Logging;

/// <summary>Unit tests for SensitiveDataScrubber.</summary>
public sealed class SensitiveDataScrubberTests
{
    private readonly SensitiveDataScrubber _scrubber;

    public SensitiveDataScrubberTests()
    {
        _scrubber = new SensitiveDataScrubber();
    }

    [Fact]
    public void SensitiveDataScrubber_CanBeCreated()
    {
        // Assert
        _scrubber.Should().NotBeNull();
    }

    [Fact]
    public void SensitiveDataScrubber_ImplementsIEventScrubber()
    {
        // Assert
        _scrubber.Should().BeAssignableTo<Portfolio.Resilience.Abstractions.IEventScrubber>();
    }

    [Fact]
    public void Scrub_CanBeCalled()
    {
        // Arrange
        var evt = new ResilienceEvent
        {
            EventType = ResilienceEventType.CallSucceeded,
            PolicyName = "test-policy"
        };

        // Act
        var result = _scrubber.Scrub(evt);

        // Assert
        result.Should().NotBeNull();
    }

    [Fact]
    public void Scrub_HandlesNullEvent()
    {
        // Act & Assert
        // Should throw ArgumentNullException for null event
        var act = () => _scrubber.Scrub(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Scrub_ReturnsScrubbedEvent()
    {
        // Arrange
        var evt = new ResilienceEvent
        {
            EventType = ResilienceEventType.CallFailed,
            PolicyName = "test-policy"
        };

        // Act
        var result = _scrubber.Scrub(evt);

        // Assert
        result.Should().BeOfType<ResilienceEvent>();
        result.EventType.Should().Be(ResilienceEventType.CallFailed);
        result.PolicyName.Should().Be("test-policy");
    }
}
