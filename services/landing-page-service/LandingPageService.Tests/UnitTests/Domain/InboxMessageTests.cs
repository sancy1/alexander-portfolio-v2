// filepath: LandingPageService.Tests/UnitTests/Domain/InboxMessageTests.cs
// layer:    Tests / UnitTests / Domain
// purpose:  Unit tests for InboxMessage entity

using FluentAssertions;
using LandingPageService.Domain.Entities;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Domain;

/// <summary>Unit tests for InboxMessage entity behavior.</summary>
public sealed class InboxMessageTests
{
    [Fact]
    public void InboxMessage_CanBeCreated_WithValidProperties()
    {
        // Arrange
        var message = new InboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = Guid.NewGuid(),
            EventType = "auth.user.created",
            RoutingKey = "auth.user.created",
            SourceService = "auth-service",
            Payload = "{\"userId\":\"123\"}",
            ReceivedAt = DateTime.UtcNow,
            Processed = false,
            RetryCount = 0,
            CreatedAt = DateTime.UtcNow
        };

        // Assert
        message.Id.Should().NotBeEmpty();
        message.EventId.Should().NotBeEmpty();
        message.EventType.Should().Be("auth.user.created");
        message.SourceService.Should().Be("auth-service");
        message.Processed.Should().BeFalse();
    }

    [Fact]
    public void InboxMessage_ProcessedAt_IsNull_WhenNotProcessed()
    {
        // Arrange
        var message = new InboxMessage
        {
            Processed = false,
            ProcessedAt = null
        };

        // Assert
        message.Processed.Should().BeFalse();
        message.ProcessedAt.Should().BeNull();
    }

    [Fact]
    public void InboxMessage_ProcessedAt_IsSet_WhenProcessed()
    {
        // Arrange
        var processedAt = DateTime.UtcNow;
        var message = new InboxMessage
        {
            Processed = true,
            ProcessedAt = processedAt
        };

        // Assert
        message.Processed.Should().BeTrue();
        message.ProcessedAt.Should().Be(processedAt);
    }

    [Fact]
    public void InboxMessage_RetryCount_Increments_OnFailure()
    {
        // Arrange
        var message = new InboxMessage
        {
            RetryCount = 0
        };

        // Act
        message.RetryCount++;

        // Assert
        message.RetryCount.Should().Be(1);
    }

    [Fact]
    public void InboxMessage_Error_IsNull_WhenHealthy()
    {
        // Arrange
        var message = new InboxMessage
        {
            Error = null
        };

        // Assert
        message.Error.Should().BeNull();
    }

    [Fact]
    public void InboxMessage_Error_IsSet_OnFailure()
    {
        // Arrange
        var error = "Processing failed: database connection timeout";
        var message = new InboxMessage
        {
            Error = error
        };

        // Assert
        message.Error.Should().Be(error);
    }
}
