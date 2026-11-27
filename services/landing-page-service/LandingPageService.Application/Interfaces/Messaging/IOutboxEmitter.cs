// filepath: LandingPageService.Application/Interfaces/Messaging/IOutboxEmitter.cs
// layer:    Application / Interfaces / Messaging
// purpose:  Contract for staging exactly one outbox row inside the caller's transaction

namespace LandingPageService.Application.Interfaces.Messaging;

/// <summary>
/// Stages a single outbox row for a domain mutation. The emitter adds the row to the
/// current change tracker; it does not commit. The caller is responsible for calling
/// SaveChangesAsync inside the same transaction as the domain mutation.
/// </summary>
/// <remarks>
/// Usage rule: every call to EmitAsync must be wrapped so that the domain change and
/// the outbox row commit together. In this codebase that means:
///   await db.Database.ExecuteInResilientTransactionAsync(async () => {
///       ...domain changes...;
///       await emitter.EmitAsync(...);
///       await db.SaveChangesAsync();
///   });
/// The emitter reads correlationId from the ambient ICorrelationIdAccessor. causationId
/// is null by default and is not exposed in this contract.
/// </remarks>
public interface IOutboxEmitter
{
    /// <summary>
    /// Stages one outbox row for the given event. The row is added to the current change
    /// tracker and committed when the caller calls SaveChangesAsync. The event id of the
    /// generated envelope is synchronized to OutboxMessage.EventId.
    /// </summary>
    /// <param name="userId">The user this event concerns.</param>
    /// <param name="userType">The user type (admin, social-user, system).</param>
    /// <param name="eventType">Namespaced event type, for example landing.intro.created.</param>
    /// <param name="routingKey">Routing key. Usually mirrors eventType.</param>
    /// <param name="payload">The domain-specific payload. Serialized into the envelope.</param>
    /// <param name="priority">Priority hint. Defaults to normal; set to high on deletes and publishes.</param>
    /// <param name="ct">Caller cancellation token.</param>
    Task EmitAsync(
        Guid userId,
        string userType,
        string eventType,
        string routingKey,
        object payload,
        string priority = "normal",
        CancellationToken ct = default);
}
