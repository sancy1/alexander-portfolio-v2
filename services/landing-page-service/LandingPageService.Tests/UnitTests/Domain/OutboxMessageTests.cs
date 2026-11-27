// filepath: LandingPageService.Tests/UnitTests/Domain/OutboxMessageTests.cs
// layer:    Tests / UnitTests / Domain
// purpose:  Unit tests for OutboxMessage entity

using FluentAssertions;
using LandingPageService.Domain.Entities;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Domain;

/// <summary>Unit tests for OutboxMessage entity behavior.</summary>
public sealed class OutboxMessageTests
{
    [Fact]
    public void OutboxMessage_CanBeCreated_WithValidProperties()
    {
        // Arrange
        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = Guid.NewGuid(),
            EventType = "landing.intro.created",
            RoutingKey = "landing.intro.created",
            Broker = "api",
            SourceService = "landing-page-service",
            Payload = "{\"test\":\"data\"}",
            IsProcessed = false,
            CreatedAt = DateTime.UtcNow
        };

        // Assert
        message.Id.Should().NotBeEmpty();
        message.EventId.Should().NotBeEmpty();
        message.EventType.Should().Be("landing.intro.created");
        message.Broker.Should().Be("api");
        message.SourceService.Should().Be("landing-page-service");
        message.IsProcessed.Should().BeFalse();
    }

    [Fact]
    public void OutboxMessage_ProcessedAt_IsNull_WhenNotProcessed()
    {
        // Arrange
        var message = new OutboxMessage
        {
            IsProcessed = false,
            ProcessedAt = null
        };

        // Assert
        message.IsProcessed.Should().BeFalse();
        message.ProcessedAt.Should().BeNull();
    }

    [Fact]
    public void OutboxMessage_ProcessedAt_IsSet_WhenProcessed()
    {
        // Arrange
        var processedAt = DateTime.UtcNow;
        var message = new OutboxMessage
        {
            IsProcessed = true,
            ProcessedAt = processedAt
        };

        // Assert
        message.IsProcessed.Should().BeTrue();
        message.ProcessedAt.Should().Be(processedAt);
    }

    [Fact]
    public void OutboxMessage_RetryCount_Increments_OnFailure()
    {
        // Arrange
        var message = new OutboxMessage
        {
            RetryCount = 0
        };

        // Act
        message.RetryCount++;

        // Assert
        message.RetryCount.Should().Be(1);
    }

    [Fact]
    public void OutboxMessage_MaxRetries_HasDefaultValue()
    {
        // Arrange
        var message = new OutboxMessage();

        // Assert
        message.MaxRetries.Should().Be(0); // Default value, should be set by configuration
    }

    [Fact]
    public void OutboxMessage_DeliveryGuarantee_HasDefaultValue()
    {
        // Arrange
        var message = new OutboxMessage();

        // Assert
        message.DeliveryGuarantee.Should().BeEmpty(); // Default value, should be set by configuration
    }
}
