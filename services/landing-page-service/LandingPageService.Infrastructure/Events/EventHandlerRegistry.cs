// filepath: LandingPageService.Infrastructure/Events/EventHandlerRegistry.cs
// layer:    Infrastructure / Events
// purpose:  Resolves the handler for an event type and dispatches to it

using LandingPageService.Application.Interfaces.Events;
using LandingPageService.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace LandingPageService.Infrastructure.Events;

/// <summary>
/// Builds a case-insensitive map from event type to handler at construction, then
/// dispatches inbox rows to the matching handler.
/// </summary>
/// <remarks>
/// Scoped. The handler set is resolved from DI each scope; the map is rebuilt per
/// scope. This avoids the captive-dependency problem that a singleton registry would
/// have with scoped handlers. A missing handler is not an error: DispatchAsync logs
/// and returns. Duplicate event types across handlers are a defect and throw at
/// construction.
/// </remarks>
public sealed class EventHandlerRegistry : IEventHandlerRegistry
{
    private readonly IReadOnlyDictionary<string, IEventHandler> _handlers;
    private readonly ILogger<EventHandlerRegistry> _logger;

    /// <summary>Creates the registry from the registered handler set.</summary>
    /// <param name="handlers">All IEventHandler implementations registered with DI.</param>
    /// <param name="logger">The logger.</param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when two handlers declare the same EventType.
    /// </exception>
    public EventHandlerRegistry(
        IEnumerable<IEventHandler> handlers,
        ILogger<EventHandlerRegistry> logger)
    {
        _logger = logger;

        var map = new Dictionary<string, IEventHandler>(StringComparer.OrdinalIgnoreCase);
        foreach (var handler in handlers)
        {
            if (string.IsNullOrWhiteSpace(handler.EventType))
            {
                throw new InvalidOperationException(
                    "A registered IEventHandler declares an empty EventType.");
            }

            if (map.TryGetValue(handler.EventType, out var existing))
            {
                throw new InvalidOperationException(
                    "Two handlers declare the same EventType: " + handler.EventType +
                    ". Existing: " + existing.GetType().Name +
                    ". Duplicate: " + handler.GetType().Name + ".");
            }

            map[handler.EventType] = handler;
        }

        _handlers = map;

        _logger.LogInformation("EventHandlerRegistry initialized with {Count} handler(s).", map.Count);
    }

    /// <inheritdoc />
    public bool HasHandler(string eventType)
    {
        if (string.IsNullOrWhiteSpace(eventType))
        {
            return false;
        }

        return _handlers.ContainsKey(eventType);
    }

    /// <inheritdoc />
    public async Task DispatchAsync(InboxMessage message, CancellationToken ct = default)
    {
        if (!_handlers.TryGetValue(message.EventType, out var handler))
        {
            _logger.LogDebug(
                "No handler registered for event type {EventType}; skipping.",
                message.EventType);
            return;
        }

        await handler.HandleAsync(message, ct);
    }
}
