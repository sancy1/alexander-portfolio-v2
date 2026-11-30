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

    /// <summary>Returns unprocessed rows for one source service, oldest first by received_at.</summary>
    Task<IReadOnlyList<InboxMessage>> GetUnprocessedAsync(string sourceService, int limit, CancellationToken ct = default);

    /// <summary>
    /// Marks the row for the given event. On success (error == null) the row is
    /// stamped processed_at. On failure retry_count is incremented and the row
    /// stays unprocessed for retry. Call only after the projection commits.
    /// </summary>
    Task MarkAsProcessedAsync(string sourceService, Guid eventId, string? error = null, CancellationToken ct = default);

    /// <summary>
    /// Dead-letters a row: marks it processed with the error recorded so it is
    /// never retried again. Used when retry_count exceeds the ceiling.
    /// </summary>
    Task MarkAsDeadLetterAsync(string sourceService, Guid eventId, string error, CancellationToken ct = default);
}
