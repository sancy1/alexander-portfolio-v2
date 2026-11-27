// filepath: LandingPageService.Tests/UnitTests/Interfaces/IOutboxEmitterTests.cs
// layer:    Tests / UnitTests / Interfaces
// purpose:  Unit tests for IOutboxEmitter interface

using FluentAssertions;
using LandingPageService.Application.Interfaces.Messaging;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Interfaces;

/// <summary>Unit tests for IOutboxEmitter interface behavior.</summary>
public sealed class IOutboxEmitterTests
{
    private sealed class TestOutboxEmitter : IOutboxEmitter
    {
        public List<(Guid UserId, string UserType, string EventType, string RoutingKey, object Payload, string Priority)> EmittedEvents { get; } = new();

        public Task EmitAsync(
            Guid userId,
            string userType,
            string eventType,
            string routingKey,
            object payload,
            string priority = "normal",
            CancellationToken ct = default)
        {
            EmittedEvents.Add((userId, userType, eventType, routingKey, payload, priority));
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task IOutboxEmitter_EmitAsync_CanBeCalled()
    {
        // Arrange
        var emitter = new TestOutboxEmitter();
        var userId = Guid.NewGuid();
        var payload = new { test = "data" };

        // Act
        await emitter.EmitAsync(
            userId: userId,
            userType: "admin",
            eventType: "landing.intro.created",
            routingKey: "landing.intro.created",
            payload: payload,
            priority: "normal");

        // Assert
        emitter.EmittedEvents.Should().HaveCount(1);
        emitter.EmittedEvents[0].UserId.Should().Be(userId);
        emitter.EmittedEvents[0].UserType.Should().Be("admin");
        emitter.EmittedEvents[0].EventType.Should().Be("landing.intro.created");
        emitter.EmittedEvents[0].RoutingKey.Should().Be("landing.intro.created");
        emitter.EmittedEvents[0].Priority.Should().Be("normal");
    }

    [Fact]
    public async Task IOutboxEmitter_EmitAsync_WithHighPriority()
    {
        // Arrange
        var emitter = new TestOutboxEmitter();
        var userId = Guid.NewGuid();
        var payload = new { test = "data" };

        // Act
        await emitter.EmitAsync(
            userId: userId,
            userType: "admin",
            eventType: "landing.content.deleted",
            routingKey: "landing.content.deleted",
            payload: payload,
            priority: "high");

        // Assert
        emitter.EmittedEvents.Should().HaveCount(1);
        emitter.EmittedEvents[0].Priority.Should().Be("high");
    }

    [Fact]
    public async Task IOutboxEmitter_EmitAsync_CanBeCalledMultipleTimes()
    {
        // Arrange
        var emitter = new TestOutboxEmitter();
        var userId = Guid.NewGuid();

        // Act
        await emitter.EmitAsync(userId, "admin", "event1", "event1", new { });
        await emitter.EmitAsync(userId, "admin", "event2", "event2", new { });
        await emitter.EmitAsync(userId, "admin", "event3", "event3", new { });

        // Assert
        emitter.EmittedEvents.Should().HaveCount(3);
    }

    [Fact]
    public async Task IOutboxEmitter_EmitAsync_WithDifferentUserTypes()
    {
        // Arrange
        var emitter = new TestOutboxEmitter();
        var userId = Guid.NewGuid();

        // Act
        await emitter.EmitAsync(userId, "admin", "event1", "event1", new { });
        await emitter.EmitAsync(userId, "social-user", "event2", "event2", new { });
        await emitter.EmitAsync(userId, "system", "event3", "event3", new { });

        // Assert
        emitter.EmittedEvents.Should().HaveCount(3);
        emitter.EmittedEvents[0].UserType.Should().Be("admin");
        emitter.EmittedEvents[1].UserType.Should().Be("social-user");
        emitter.EmittedEvents[2].UserType.Should().Be("system");
    }
}
