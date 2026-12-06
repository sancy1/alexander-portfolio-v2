namespace ProfessionalNetworkService.Application.Interfaces;

/// <summary>
/// Publishes content-mutation events to the platform search-service so it can
/// index/unindex documents. Fire-and-forget: failures are logged, never thrown.
/// </summary>
public interface ISearchIndexPublisher
{
    /// <param name="operation">"create" | "update" | "delete"</param>
    /// <param name="entityType">Adapter entity type, e.g. "skill".</param>
    /// <param name="entityId">Source entity id.</param>
    /// <param name="payload">Full document payload JSON-serializable to the adapter contract.</param>
    Task PublishAsync(string operation, string entityType, Guid entityId, object? payload, CancellationToken ct = default);
}
