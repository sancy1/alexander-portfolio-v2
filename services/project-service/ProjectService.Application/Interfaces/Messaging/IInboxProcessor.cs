// filepath: ProjectService.Application/Interfaces/Messaging/IInboxProcessor.cs
// layer:    Application / Interfaces / Messaging
// purpose:  Contract for staging, draining, and marking inbound events

using ProjectService.Domain.Entities;

namespace ProjectService.Application.Interfaces.Messaging;

/// <summary>
/// The consumer-side counterpart to IOutboxEmitter. Stages inbound events, drains the
/// unprocessed backlog, and marks rows processed once their side effect has committed.
/// </summary>
/// <remarks>
/// The rule never to break: MarkAsProcessedAsync must never be called before the
/// handler's database transaction has committed. Marking early and then failing loses
/// the event silently. The order is always:
///   InsertIfNotExistsAsync -> handler transaction commits -> MarkAsProcessedAsync.
/// GetUnprocessedAsync returns rows in received_at ascending order, so the poller
/// drains oldest-first.
/// </remarks>
public interface IInboxProcessor
{
    /// <summary>
    /// Stages an inbound event. Returns true when a new row was inserted; false when the
    /// event was already present (dedup on EventId). Never throws for a duplicate.
    /// </summary>
    /// <param name="message">The inbound event to stage.</param>
    /// <param name="ct">Caller cancellation token.</param>
    /// <returns>True when inserted; false when a duplicate was detected.</returns>
    Task<bool> InsertIfNotExistsAsync(InboxMessage message, CancellationToken ct = default);

    /// <summary>
    /// Returns up to the requested number of unprocessed rows, oldest first by received_at.
    /// The poller drains this backlog before fetching new events.
    /// </summary>
    /// <param name="limit">Maximum number of rows to return.</param>
    /// <param name="ct">Caller cancellation token.</param>
    /// <returns>The unprocessed rows, oldest first.</returns>
    Task<IReadOnlyList<InboxMessage>> GetUnprocessedAsync(int limit, CancellationToken ct = default);

    /// <summary>
    /// Marks the row for the given event. On success (error == null) the row is
    /// stamped processed_at and Processed becomes true. On failure (error != null)
    /// retry_count is incremented, error is recorded, and Processed stays false so
    /// the row is retried. Must be called only after the handler's transaction has
    /// committed - never before.
    /// </summary>
    Task MarkAsProcessedAsync(Guid eventId, string? error = null, CancellationToken ct = default);
}
