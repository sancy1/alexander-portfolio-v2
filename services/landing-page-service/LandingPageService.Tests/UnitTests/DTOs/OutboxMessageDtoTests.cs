// filepath: LandingPageService.Tests/UnitTests/DTOs/OutboxMessageDtoTests.cs
// layer:    Tests / UnitTests / DTOs
// purpose:  Unit tests for OutboxMessageDto

using FluentAssertions;
using LandingPageService.API.DTOs;
using Xunit;

namespace LandingPageService.Tests.UnitTests.DTOs;

/// <summary>Unit tests for OutboxMessageDto.</summary>
public sealed class OutboxMessageDtoTests
{
    [Fact]
    public void OutboxMessageDto_CanBeCreated_WithDefaultValues()
    {
        // Arrange & Act
        var dto = new OutboxMessageDto();

        // Assert
        dto.Id.Should().BeEmpty();
        dto.EventType.Should().BeEmpty();
        dto.RoutingKey.Should().BeEmpty();
        dto.Payload.Should().BeEmpty();
        dto.CreatedAt.Should().Be(default);
    }

    [Fact]
    public void OutboxMessageDto_CanBeCreated_WithCustomValues()
    {
        // Arrange
        var id = Guid.NewGuid();
        var eventType = "landing.intro.created";
        var routingKey = "landing.intro.created";
        var payload = "{\"test\":\"data\"}";
        var createdAt = DateTime.UtcNow;

        // Act
        var dto = new OutboxMessageDto
        {
            Id = id,
            EventType = eventType,
            RoutingKey = routingKey,
            Payload = payload,
            CreatedAt = createdAt
        };

        // Assert
        dto.Id.Should().Be(id);
        dto.EventType.Should().Be(eventType);
        dto.RoutingKey.Should().Be(routingKey);
        dto.Payload.Should().Be(payload);
        dto.CreatedAt.Should().Be(createdAt);
    }

    [Fact]
    public void OutboxMessageDto_HasExactlyFiveProperties()
    {
        // Arrange & Act
        var dto = new OutboxMessageDto();
        var properties = typeof(OutboxMessageDto).GetProperties();

        // Assert
        properties.Should().HaveCount(5);
        properties.Select(p => p.Name).Should().BeEquivalentTo(
            "Id", "EventType", "RoutingKey", "Payload", "CreatedAt");
    }
}
