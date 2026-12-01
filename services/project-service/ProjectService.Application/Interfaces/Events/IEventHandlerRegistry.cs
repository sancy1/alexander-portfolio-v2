// filepath: ProjectService.Application/Interfaces/Events/IEventHandlerRegistry.cs
// layer:    Application / Interfaces / Events
// purpose:  Contract for resolving and dispatching to the handler for an event type

using ProjectService.Domain.Entities;

namespace ProjectService.Application.Interfaces.Events;

/// <summary>
/// Maps an event type to its handler and dispatches an inbox row to it. The poller
/// and the inbound endpoint depend on this contract; the registry implementation is
/// the only place that knows about the registered handler set.
/// </summary>
/// <remarks>
/// A missing handler is not an error. A producer may emit an event type that no handler
/// yet processes; DispatchAsync logs and returns normally in that case. Lookups are
/// case-insensitive. Handlers are resolved by the composition root; the registry does
/// not register them.
/// </remarks>
public interface IEventHandlerRegistry
{
    /// <summary>
    /// Dispatches the inbox row to the handler registered for its EventType. Returns
    /// normally when a handler runs successfully, and also when no handler is registered
    /// for the event type. Throws only when the handler itself throws.
    /// </summary>
    /// <param name="message">The inbox row to dispatch.</param>
    /// <param name="ct">Caller cancellation token.</param>
    Task DispatchAsync(InboxMessage message, CancellationToken ct = default);

    /// <summary>
    /// Returns true when a handler is registered for the given event type.
    /// Comparison is case-insensitive. Null or whitespace returns false.
    /// </summary>
    /// <param name="eventType">The event type to look up.</param>
    bool HasHandler(string eventType);
}
