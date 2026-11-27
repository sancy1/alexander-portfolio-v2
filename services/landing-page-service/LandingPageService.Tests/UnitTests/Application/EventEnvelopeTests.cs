// filepath: LandingPageService.Tests/UnitTests/Application/EventEnvelopeTests.cs
// layer:    Tests / UnitTests / Application
// purpose:  Unit tests for EventEnvelope

using FluentAssertions;
using LandingPageService.Application.Common;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Application;

/// <summary>Unit tests for EventEnvelope serialization and defaults.</summary>
public sealed class EventEnvelopeTests
{
    [Fact]
    public void EventEnvelope_CanBeCreated_WithDefaultValues()
    {
        // Arrange & Act
        var envelope = new EventEnvelope();

        // Assert
        envelope.EventId.Should().NotBeNullOrEmpty();
        envelope.EventType.Should().BeEmpty();
        envelope.SourceService.Should().Be("landing-page-service");
        envelope.Timestamp.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        envelope.Version.Should().Be("1.0");
        envelope.Priority.Should().Be("normal");
    }

    [Fact]
    public void EventEnvelope_CanBeCreated_WithCustomValues()
    {
        // Arrange
        var eventId = Guid.NewGuid().ToString();
        var timestamp = DateTime.UtcNow;
        var userId = Guid.NewGuid().ToString();
        var correlationId = Guid.NewGuid().ToString();

        // Act
        var envelope = new EventEnvelope
        {
            EventId = eventId,
            EventType = "landing.intro.created",
            SourceService = "landing-page-service",
            Timestamp = timestamp,
            UserId = userId,
            UserType = "admin",
            Priority = "high",
            CorrelationId = correlationId,
            Payload = new { test = "data" }
        };

        // Assert
        envelope.EventId.Should().Be(eventId);
        envelope.EventType.Should().Be("landing.intro.created");
        envelope.UserId.Should().Be(userId);
        envelope.UserType.Should().Be("admin");
        envelope.Priority.Should().Be("high");
        envelope.CorrelationId.Should().Be(correlationId);
    }

    [Fact]
    public void EventEnvelope_Priority_DefaultsToNormal()
    {
        // Arrange & Act
        var envelope = new EventEnvelope();

        // Assert
        envelope.Priority.Should().Be("normal");
    }

    [Fact]
    public void EventEnvelope_SourceService_IsAlwaysLandingPageService()
    {
        // Arrange & Act
        var envelope = new EventEnvelope();

        // Assert
        envelope.SourceService.Should().Be("landing-page-service");
    }

    [Fact]
    public void EventEnvelope_Version_IsAlways1_0()
    {
        // Arrange & Act
        var envelope = new EventEnvelope();

        // Assert
        envelope.Version.Should().Be("1.0");
    }

    [Fact]
    public void EventEnvelope_CanHaveNullOptionalFields()
    {
        // Arrange & Act
        var envelope = new EventEnvelope
        {
            UserId = null,
            UserType = null,
            CorrelationId = null,
            CausationId = null,
            Payload = null
        };

        // Assert
        envelope.UserId.Should().BeNull();
        envelope.UserType.Should().BeNull();
        envelope.CorrelationId.Should().BeNull();
        envelope.CausationId.Should().BeNull();
        envelope.Payload.Should().BeNull();
    }
}
