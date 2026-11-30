// File: ActivityService.Application/Interfaces/Events/IActivityProjector.cs
// Purpose: Contract for projecting an inbox event into an activity_events row.

using ActivityService.Domain.Entities;

namespace ActivityService.Application.Interfaces.Events;

/// <summary>
/// Classifies an inbound event and writes the corresponding activity_events row.
/// Unmapped event types are stored as category=system, subtype=unmapped — never dropped.
/// </summary>
public interface IActivityProjector
{
    /// <summary>
    /// Projects the inbox row into activity_events. Returns true when a row was
    /// inserted (or already existed — dedup is idempotent). Throws on failure so the
    /// inbox row is retried.
    /// </summary>
    Task<bool> ProjectAsync(InboxMessage message, CancellationToken ct = default);
}
