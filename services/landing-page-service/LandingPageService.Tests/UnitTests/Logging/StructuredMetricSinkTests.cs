// filepath: LandingPageService.Tests/UnitTests/Logging/StructuredMetricSinkTests.cs
// layer:    Tests / UnitTests / Logging
// purpose:  Unit tests for StructuredMetricSink

using FluentAssertions;
using LandingPageService.Infrastructure.Logging;
using Portfolio.Resilience.Abstractions;
using Portfolio.Resilience.Sinks;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Logging;

/// <summary>Unit tests for StructuredMetricSink.</summary>
public sealed class StructuredMetricSinkTests
{
    private readonly InMemoryMetricSink _inMemorySink;
    private readonly StructuredMetricSink _sink;

    public StructuredMetricSinkTests()
    {
        _inMemorySink = new InMemoryMetricSink();
        _sink = new StructuredMetricSink(_inMemorySink);
    }

    [Fact]
    public void StructuredMetricSink_CanBeCreated()
    {
        // Assert
        _sink.Should().NotBeNull();
    }

    [Fact]
    public void StructuredMetricSink_ImplementsIMetricSink()
    {
        // Assert
        _sink.Should().BeAssignableTo<IMetricSink>();
    }

    [Fact]
    public void RecordCall_CanBeCalled()
    {
        // Arrange
        var policyName = "test-policy";
        var duration = TimeSpan.FromMilliseconds(100);
        var succeeded = true;
        var attempt = 1;

        // Act & Assert (should not throw)
        _sink.RecordCall(policyName, duration, succeeded, attempt);
    }

    [Fact]
    public void RecordCall_HandlesMultipleCalls()
    {
        // Arrange
        var policyName = "test-policy";

        // Act & Assert (should not throw)
        for (int i = 0; i < 10; i++)
        {
            _sink.RecordCall(policyName, TimeSpan.FromMilliseconds(i * 10), i % 2 == 0, i);
        }
    }

    [Fact]
    public void RecordCall_HandlesDifferentPolicyNames()
    {
        // Arrange
        var policyNames = new[] { "policy1", "policy2", "policy3" };

        // Act & Assert (should not throw)
        foreach (var policyName in policyNames)
        {
            _sink.RecordCall(policyName, TimeSpan.FromMilliseconds(50), true, 1);
        }
    }

    [Fact]
    public void RecordCall_HandlesFailedCalls()
    {
        // Arrange
        var policyName = "test-policy";
        var duration = TimeSpan.FromMilliseconds(200);
        var succeeded = false;
        var attempt = 3;

        // Act & Assert (should not throw)
        _sink.RecordCall(policyName, duration, succeeded, attempt);
    }
}
