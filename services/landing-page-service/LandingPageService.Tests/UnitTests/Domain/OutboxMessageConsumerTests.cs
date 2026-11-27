// filepath: LandingPageService.Tests/UnitTests/Domain/OutboxMessageConsumerTests.cs
// layer:    Tests / UnitTests / Domain
// purpose:  Unit tests for OutboxMessageConsumer entity

using FluentAssertions;
using LandingPageService.Domain.Entities;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Domain;

/// <summary>Unit tests for OutboxMessageConsumer entity behavior.</summary>
public sealed class OutboxMessageConsumerTests
{
    [Fact]
    public void OutboxMessageConsumer_CanBeCreated_WithValidProperties()
    {
        // Arrange
        var consumer = new OutboxMessageConsumer
        {
            Id = Guid.NewGuid(),
            OutboxMessageId = Guid.NewGuid(),
            ConsumerId = "notification-service",
            ProcessedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };

        // Assert
        consumer.Id.Should().NotBeEmpty();
        consumer.OutboxMessageId.Should().NotBeEmpty();
        consumer.ConsumerId.Should().Be("notification-service");
        consumer.ProcessedAt.Should().NotBeNull();
    }

    [Fact]
    public void OutboxMessageConsumer_ProcessedAt_IsNull_WhenNotProcessed()
    {
        // Arrange
        var consumer = new OutboxMessageConsumer
        {
            ProcessedAt = null
        };

        // Assert
        consumer.ProcessedAt.Should().BeNull();
    }

    [Fact]
    public void OutboxMessageConsumer_ProcessedAt_IsSet_WhenProcessed()
    {
        // Arrange
        var processedAt = DateTime.UtcNow;
        var consumer = new OutboxMessageConsumer
        {
            ProcessedAt = processedAt
        };

        // Assert
        consumer.ProcessedAt.Should().Be(processedAt);
    }

    [Fact]
    public void OutboxMessageConsumer_CanHaveMultipleConsumers()
    {
        // Arrange
        var outboxMessageId = Guid.NewGuid();
        
        var consumer1 = new OutboxMessageConsumer
        {
            OutboxMessageId = outboxMessageId,
            ConsumerId = "notification-service"
        };
        
        var consumer2 = new OutboxMessageConsumer
        {
            OutboxMessageId = outboxMessageId,
            ConsumerId = "landing-page-service"
        };

        // Assert
        consumer1.OutboxMessageId.Should().Be(consumer2.OutboxMessageId);
        consumer1.ConsumerId.Should().NotBe(consumer2.ConsumerId);
    }
}
