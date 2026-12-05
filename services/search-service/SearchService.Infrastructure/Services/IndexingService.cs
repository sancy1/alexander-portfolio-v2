using SearchService.Application.Interfaces.Indexing;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Application.Interfaces.Services;
using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Services;

public class IndexingService : IIndexingService
{
    private const int ReindexBatchLimit = 5000;

    private readonly ISearchDocumentRepository _documentRepository;
    private readonly ISearchIndexOutboxRepository _outboxRepository;
    private readonly IContentTypeRepository _contentTypeRepository;
    private readonly IEnumerable<IContentIndexingAdapter> _adapters;

    public IndexingService(
        ISearchDocumentRepository documentRepository,
        ISearchIndexOutboxRepository outboxRepository,
        IContentTypeRepository contentTypeRepository,
        IEnumerable<IContentIndexingAdapter> adapters)
    {
        _documentRepository = documentRepository;
        _outboxRepository = outboxRepository;
        _contentTypeRepository = contentTypeRepository;
        _adapters = adapters;
    }

    public async Task IndexDocumentAsync(SearchDocument document, CancellationToken cancellationToken = default)
    {
        var existing = await _documentRepository.GetByEntityAsync(document.EntityType, document.EntityId, cancellationToken);

        if (existing != null)
        {
            document.Id = existing.Id;
            await _documentRepository.UpdateAsync(document, cancellationToken);
        }
        else
        {
            await _documentRepository.AddAsync(document, cancellationToken);
        }
    }

    public async Task IndexFromPayloadAsync(string entityType, Guid entityId, string? payload, CancellationToken cancellationToken = default)
    {
        var adapter = _adapters.FirstOrDefault(a => a.CanHandle(entityType))
            ?? throw new InvalidOperationException($"No adapter found for entity type: {entityType}");

        var documents = await adapter.ExtractDocumentsAsync(payload ?? string.Empty, cancellationToken);

        foreach (var document in documents)
        {
            await IndexDocumentAsync(document, cancellationToken);
        }
    }

    public async Task RemoveDocumentAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default)
    {
        await _documentRepository.DeleteAsync(entityType, entityId, cancellationToken);
    }

    public async Task ReindexAllAsync(CancellationToken cancellationToken = default)
    {
        var messages = await _outboxRepository.GetAllAsync(ReindexBatchLimit, cancellationToken);
        await ReplayOutboxMessagesAsync(messages, cancellationToken);
    }

    public async Task ReindexCategoryAsync(string category, CancellationToken cancellationToken = default)
    {
        var contentTypes = await _contentTypeRepository.GetAllAsync(activeOnly: false, cancellationToken);
        var entityTypes = contentTypes
            .Where(ct => string.Equals(ct.Category, category, StringComparison.OrdinalIgnoreCase))
            .Select(ct => ct.EntityType)
            .Distinct()
            .ToList();

        var messages = await _outboxRepository.GetByEntityTypesAsync(entityTypes, ReindexBatchLimit, cancellationToken);
        await ReplayOutboxMessagesAsync(messages, cancellationToken);
    }

    public async Task ReindexDocumentAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default)
    {
        var messages = await _outboxRepository.GetByEntityAsync(entityType, entityId, cancellationToken);
        await ReplayOutboxMessagesAsync(messages, cancellationToken);
    }

    public async Task<IndexingHealth> GetIndexingHealthAsync(CancellationToken cancellationToken = default)
    {
        var documents = await _documentRepository.GetAllAsync(cancellationToken);
        var pendingCount = await _outboxRepository.GetPendingCountAsync(cancellationToken);
        var failedCount = await _outboxRepository.GetFailedCountAsync(cancellationToken);

        return new IndexingHealth
        {
            TotalDocuments = documents.Count(),
            DocumentsByCategory = documents.GroupBy(d => d.Category).ToDictionary(g => g.Key, g => g.Count()),
            PendingOutboxMessages = pendingCount,
            FailedOutboxMessages = failedCount,
            LastReconciliation = DateTime.UtcNow,
            LastSuccessfulIndexing = DateTime.UtcNow
        };
    }

    private async Task ReplayOutboxMessagesAsync(IEnumerable<SearchIndexOutbox> messages, CancellationToken cancellationToken)
    {
        foreach (var outbox in messages.OrderBy(m => m.CreatedAt))
        {
            await ProcessOutboxMessageAsync(outbox, cancellationToken);
        }
    }

    private async Task ProcessOutboxMessageAsync(SearchIndexOutbox outbox, CancellationToken cancellationToken)
    {
        try
        {
            outbox.Status = "processing";
            await _outboxRepository.UpdateAsync(outbox, cancellationToken);

            if (outbox.Operation.Equals("delete", StringComparison.OrdinalIgnoreCase))
            {
                await RemoveDocumentAsync(outbox.EntityType, outbox.EntityId, cancellationToken);
            }
            else
            {
                await IndexFromPayloadAsync(outbox.EntityType, outbox.EntityId, outbox.Payload, cancellationToken);
            }

            outbox.Status = "completed";
            outbox.ProcessedAt = DateTime.UtcNow;
            outbox.LastError = null;
            await _outboxRepository.UpdateAsync(outbox, cancellationToken);
        }
        catch (Exception ex)
        {
            outbox.Status = "failed";
            outbox.RetryCount++;
            outbox.LastError = ex.Message;

            if (outbox.RetryCount >= outbox.MaxRetries)
            {
                outbox.Status = "permanently_failed";
            }

            await _outboxRepository.UpdateAsync(outbox, cancellationToken);
        }
    }
}
