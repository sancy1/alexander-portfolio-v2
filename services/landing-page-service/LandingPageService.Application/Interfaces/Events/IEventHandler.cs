// filepath: LandingPageService.Application/Interfaces/Events/IEventHandler.cs
// layer:    Application / Interfaces / Events
// purpose:  Contract for a single inbound-event handler keyed by event type

using LandingPageService.Domain.Entities;

namespace LandingPageService.Application.Interfaces.Events;

/// <summary>
/// Handles one class of inbound event. Implementations register with DI as
/// IEventHandler and declare the exact EventType they handle.
/// </summary>
/// <remarks>
/// The handler receives the full InboxMessage so it can read EventId, SourceService,
/// Payload, and ReceivedAt without a contract change. The registry dispatches to the
/// handler whose EventType matches, using case-insensitive comparison.
/// The handler must not mark the inbox row processed. The poller does that only after
/// HandleAsync returns successfully. A handler that returns normally is treated as
/// success; a handler that throws causes the poller to record the error and retry.
/// </remarks>
public interface IEventHandler
{
    /// <summary>
    /// The event type this handler processes. Must match the inbox row EventType
    /// exactly (case-insensitive). One handler per event type.
    /// </summary>
    string EventType { get; }

    /// <summary>
    /// Handles the event. Returns normally on success. Throws on failure so the poller
    /// can record the error and retry. Must not call MarkAsProcessedAsync.
    /// </summary>
    /// <param name="message">The inbox row to process.</param>
    /// <param name="ct">Caller cancellation token.</param>
    Task HandleAsync(InboxMessage message, CancellationToken ct = default);
}
