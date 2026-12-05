using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Services;

public interface IIndexingService
{
    Task IndexDocumentAsync(SearchDocument document, CancellationToken cancellationToken = default);
    Task IndexFromPayloadAsync(string entityType, Guid entityId, string? payload, CancellationToken cancellationToken = default);
    Task RemoveDocumentAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default);
    Task ReindexAllAsync(CancellationToken cancellationToken = default);
    Task ReindexCategoryAsync(string category, CancellationToken cancellationToken = default);
    Task ReindexDocumentAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default);
    Task<IndexingHealth> GetIndexingHealthAsync(CancellationToken cancellationToken = default);
}

public class IndexingHealth
{
    public int TotalDocuments { get; set; }
    public Dictionary<string, int> DocumentsByCategory { get; set; } = new();
    public int PendingOutboxMessages { get; set; }
    public int FailedOutboxMessages { get; set; }
    public DateTime? LastReconciliation { get; set; }
    public DateTime? LastSuccessfulIndexing { get; set; }
}
