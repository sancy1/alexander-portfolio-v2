// File: ActivityService.Application/Interfaces/Messaging/IInboxProcessor.cs
// Purpose: Contract for staging, draining, and marking inbound events.

using ActivityService.Domain.Entities;

namespace ActivityService.Application.Interfaces.Messaging;

/// <summary>
/// Stages inbound events, drains the unprocessed backlog, and marks rows processed
/// once their projection has committed.
/// </summary>
public interface IInboxProcessor
{
    /// <summary>Stages an inbound event. Returns true when a new row was inserted.</summary>
    Task<bool> InsertIfNotExistsAsync(InboxMessage message, CancellationToken ct = default);

    /// <summary>Returns unprocessed rows, oldest first by received_at.</summary>
    Task<IReadOnlyList<InboxMessage>> GetUnprocessedAsync(int limit, CancellationToken ct = default);

    /// <summary>
    /// Marks the row for the given event. On success (error == null) the row is
    /// stamped processed_at. On failure retry_count is incremented and the row
    /// stays unprocessed for retry. Call only after the projection commits.
    /// </summary>
    Task MarkAsProcessedAsync(Guid eventId, string? error = null, CancellationToken ct = default);
}
