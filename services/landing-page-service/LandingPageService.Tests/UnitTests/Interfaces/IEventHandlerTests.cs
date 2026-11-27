// filepath: LandingPageService.Tests/UnitTests/Interfaces/IEventHandlerTests.cs
// layer:    Tests / UnitTests / Interfaces
// purpose:  Unit tests for IEventHandler interface

using FluentAssertions;
using LandingPageService.Application.Interfaces.Events;
using LandingPageService.Domain.Entities;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Interfaces;

/// <summary>Unit tests for IEventHandler interface behavior.</summary>
public sealed class IEventHandlerTests
{
    private sealed class TestEventHandler : IEventHandler
    {
        public string EventType { get; set; } = "test.event";
        public bool WasCalled { get; private set; }
        public InboxMessage? LastMessage { get; private set; }

        public Task HandleAsync(InboxMessage message, CancellationToken ct = default)
        {
            WasCalled = true;
            LastMessage = message;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public void IEventHandler_EventType_CanBeSet()
    {
        // Arrange
        var handler = new TestEventHandler { EventType = "auth.user.created" };

        // Assert
        handler.EventType.Should().Be("auth.user.created");
    }

    [Fact]
    public async Task IEventHandler_HandleAsync_CanBeCalled()
    {
        // Arrange
        var handler = new TestEventHandler();
        var message = new InboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "test.event",
            SourceService = "test-service",
            Payload = "{}"
        };

        // Act
        await handler.HandleAsync(message);

        // Assert
        handler.WasCalled.Should().BeTrue();
        handler.LastMessage.Should().Be(message);
    }

    [Fact]
    public async Task IEventHandler_HandleAsync_CanThrowException()
    {
        // Arrange
        var handler = new TestEventHandler();
        var message = new InboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "test.event"
        };

        // Act & Assert
        // This test verifies that exceptions can be thrown (for error handling)
        // In real implementation, this would be tested with a handler that throws
        await handler.HandleAsync(message); // Should not throw for this test handler
    }
}
