// filepath: LandingPageService.Tests/UnitTests/Interfaces/IEventHandlerRegistryTests.cs
// layer:    Tests / UnitTests / Interfaces
// purpose:  Unit tests for IEventHandlerRegistry interface

using FluentAssertions;
using LandingPageService.Application.Interfaces.Events;
using LandingPageService.Domain.Entities;
using Xunit;

namespace LandingPageService.Tests.UnitTests.Interfaces;

/// <summary>Unit tests for IEventHandlerRegistry interface behavior.</summary>
public sealed class IEventHandlerRegistryTests
{
    private sealed class TestEventHandlerRegistry : IEventHandlerRegistry
    {
        private readonly Dictionary<string, IEventHandler> _handlers = new(StringComparer.OrdinalIgnoreCase);

        public void RegisterHandler(IEventHandler handler)
        {
            _handlers[handler.EventType] = handler;
        }

        public Task DispatchAsync(InboxMessage message, CancellationToken ct = default)
        {
            if (_handlers.TryGetValue(message.EventType, out var handler))
            {
                return handler.HandleAsync(message, ct);
            }
            return Task.CompletedTask;
        }

        public bool HasHandler(string eventType)
        {
            return _handlers.ContainsKey(eventType);
        }
    }

    private sealed class TestEventHandler : IEventHandler
    {
        public string EventType { get; set; } = "test.event";
        public bool WasCalled { get; private set; }

        public Task HandleAsync(InboxMessage message, CancellationToken ct = default)
        {
            WasCalled = true;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public void IEventHandlerRegistry_HasHandler_ReturnsFalse_ForUnknownEvent()
    {
        // Arrange
        var registry = new TestEventHandlerRegistry();

        // Act & Assert
        registry.HasHandler("unknown.event").Should().BeFalse();
    }

    [Fact]
    public void IEventHandlerRegistry_HasHandler_ReturnsTrue_ForRegisteredEvent()
    {
        // Arrange
        var registry = new TestEventHandlerRegistry();
        var handler = new TestEventHandler { EventType = "test.event" };
        registry.RegisterHandler(handler);

        // Act & Assert
        registry.HasHandler("test.event").Should().BeTrue();
    }

    [Fact]
    public void IEventHandlerRegistry_HasHandler_IsCaseInsensitive()
    {
        // Arrange
        var registry = new TestEventHandlerRegistry();
        var handler = new TestEventHandler { EventType = "Test.Event" };
        registry.RegisterHandler(handler);

        // Act & Assert
        registry.HasHandler("test.event").Should().BeTrue();
        registry.HasHandler("TEST.EVENT").Should().BeTrue();
    }

    [Fact]
    public async Task IEventHandlerRegistry_DispatchAsync_CallsHandler()
    {
        // Arrange
        var registry = new TestEventHandlerRegistry();
        var handler = new TestEventHandler { EventType = "test.event" };
        registry.RegisterHandler(handler);

        var message = new InboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "test.event",
            SourceService = "test-service"
        };

        // Act
        await registry.DispatchAsync(message);

        // Assert
        handler.WasCalled.Should().BeTrue();
    }

    [Fact]
    public async Task IEventHandlerRegistry_DispatchAsync_DoesNothing_ForUnknownEvent()
    {
        // Arrange
        var registry = new TestEventHandlerRegistry();
        var message = new InboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "unknown.event",
            SourceService = "test-service"
        };

        // Act & Assert (should not throw)
        await registry.DispatchAsync(message);
    }
}
