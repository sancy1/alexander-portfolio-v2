// filepath: LandingPageService.Tests/UnitTests/Logging/StructuredLogSinkTests.cs
// layer:    Tests / UnitTests / Logging
// purpose:  Unit tests for StructuredLogSink

using FluentAssertions;
using LandingPageService.Infrastructure.Logging;
using Microsoft.Extensions.Logging;
using Moq;
using Portfolio.Resilience.Abstractions;
using Portfolio.Resilience.Events;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Logging;

/// <summary>Unit tests for StructuredLogSink.</summary>
public sealed class StructuredLogSinkTests
{
    private readonly Mock<ILogger<StructuredLogSink>> _mockLogger;
    private readonly StructuredLogSink _sink;

    public StructuredLogSinkTests()
    {
        _mockLogger = new Mock<ILogger<StructuredLogSink>>();
        _sink = new StructuredLogSink(_mockLogger.Object);
    }

    [Fact]
    public void StructuredLogSink_CanBeCreated()
    {
        // Assert
        _sink.Should().NotBeNull();
    }

    [Fact]
    public void StructuredLogSink_ImplementsILogSink()
    {
        // Assert
        _sink.Should().BeAssignableTo<ILogSink>();
    }

    [Fact]
    public void Emit_CanBeCalled()
    {
        // Arrange
        var evt = new ResilienceEvent
        {
            EventType = ResilienceEventType.CallSucceeded,
            PolicyName = "test-policy"
        };

        // Act & Assert (should not throw)
        _sink.Emit(evt);
    }

    [Fact]
    public void Emit_HandlesDifferentEventTypes()
    {
        // Arrange
        var eventTypes = new[]
        {
            ResilienceEventType.CallFailed,
            ResilienceEventType.CircuitOpened,
            ResilienceEventType.CircuitClosed,
            ResilienceEventType.CircuitHalfOpened,
            ResilienceEventType.FallbackUsed,
            ResilienceEventType.TimeoutBreached,
            ResilienceEventType.RateLimited,
            ResilienceEventType.BulkheadRejected,
            ResilienceEventType.RetryAttempted,
            ResilienceEventType.CallSucceeded,
            ResilienceEventType.CallStarted,
            ResilienceEventType.HedgeWon,
            ResilienceEventType.HedgeLost,
            ResilienceEventType.HedgeCancelled
        };

        // Act & Assert (should not throw for any event type)
        foreach (var eventType in eventTypes)
        {
            var evt = new ResilienceEvent
            {
                EventType = eventType,
                PolicyName = "test-policy"
            };
            
            _sink.Emit(evt);
        }
    }

    [Fact]
    public void Emit_HandlesNullEvent()
    {
        // Act & Assert (should not throw)
        _sink.Emit(null!);
    }
}
