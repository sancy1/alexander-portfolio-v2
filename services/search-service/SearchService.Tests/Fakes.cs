using SearchService.Application.Interfaces.Indexing;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Domain.Entities;

namespace SearchService.Tests;

public class FakeSearchDocumentRepository : ISearchDocumentRepository
{
    public List<SearchDocument> Documents { get; } = new();

    public Task<SearchDocument?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(Documents.FirstOrDefault(d => d.Id == id));

    public Task<SearchDocument?> GetByEntityAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default)
        => Task.FromResult(Documents.FirstOrDefault(d => d.EntityType == entityType && d.EntityId == entityId));

    public Task<IEnumerable<SearchDocument>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchDocument>>(Documents.Where(d => ids.Contains(d.Id)));

    public Task<IEnumerable<SearchDocument>> SearchAsync(string query, string? category, int page, int pageSize, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchDocument>>(Documents);

    public Task<IEnumerable<SearchDocument>> SearchWithFuzzyAsync(string query, string? category, int page, int pageSize, double similarityThreshold = 0.3, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchDocument>>(Documents);

    public Task<int> CountAsync(string query, string? category, CancellationToken cancellationToken = default)
        => Task.FromResult(Documents.Count);

    public Task<int> CountWithFuzzyAsync(string query, string? category, double similarityThreshold = 0.3, CancellationToken cancellationToken = default)
        => Task.FromResult(Documents.Count);

    public Task<Dictionary<string, int>> GetFacetsAsync(string? query, CancellationToken cancellationToken = default)
        => Task.FromResult(new Dictionary<string, int>());

    public Task AddAsync(SearchDocument document, CancellationToken cancellationToken = default)
    {
        if (document.Id == Guid.Empty) document.Id = Guid.NewGuid();
        Documents.Add(document);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SearchDocument document, CancellationToken cancellationToken = default)
    {
        var index = Documents.FindIndex(d => d.Id == document.Id);
        if (index >= 0) Documents[index] = document;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default)
    {
        Documents.RemoveAll(d => d.EntityType == entityType && d.EntityId == entityId);
        return Task.CompletedTask;
    }

    public Task<IEnumerable<SearchDocument>> GetAllAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchDocument>>(Documents);
}

public class FakeOutboxRepository : ISearchIndexOutboxRepository
{
    public List<SearchIndexOutbox> Messages { get; } = new();

    public Task AddAsync(SearchIndexOutbox outbox, CancellationToken cancellationToken = default)
    {
        if (outbox.Id == Guid.Empty) outbox.Id = Guid.NewGuid();
        Messages.Add(outbox);
        return Task.CompletedTask;
    }

    public Task<IEnumerable<SearchIndexOutbox>> GetPendingAsync(int limit, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchIndexOutbox>>(Messages.Where(m => m.Status == "pending").Take(limit));

    public Task<IEnumerable<SearchIndexOutbox>> GetAllAsync(int limit, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchIndexOutbox>>(Messages.Where(m => m.Status != "permanently_failed").Take(limit));

    public Task<IEnumerable<SearchIndexOutbox>> GetByEntityAsync(string entityType, Guid entityId, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchIndexOutbox>>(Messages.Where(m => m.EntityType == entityType && m.EntityId == entityId));

    public Task<IEnumerable<SearchIndexOutbox>> GetByEntityTypesAsync(IEnumerable<string> entityTypes, int limit, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchIndexOutbox>>(Messages.Where(m => entityTypes.Contains(m.EntityType)).Take(limit));

    public Task<SearchIndexOutbox?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(Messages.FirstOrDefault(m => m.Id == id));

    public Task UpdateAsync(SearchIndexOutbox outbox, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<int> GetPendingCountAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(Messages.Count(m => m.Status == "pending"));

    public Task<int> GetFailedCountAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(Messages.Count(m => m.Status == "failed" || m.Status == "permanently_failed"));
}

public class FakeContentTypeRepository : IContentTypeRepository
{
    public List<SearchContentType> ContentTypes { get; } = new();

    public Task<IEnumerable<SearchContentType>> GetAllAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<SearchContentType>>(ContentTypes.Where(ct => !activeOnly || ct.IsActive));

    public Task<SearchContentType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(ContentTypes.FirstOrDefault(ct => ct.Id == id));

    public Task<SearchContentType?> GetByServiceAndEntityAsync(string serviceName, string entityType, CancellationToken cancellationToken = default)
        => Task.FromResult(ContentTypes.FirstOrDefault(ct => ct.ServiceName == serviceName && ct.EntityType == entityType));

    public Task AddAsync(SearchContentType contentType, CancellationToken cancellationToken = default)
    {
        ContentTypes.Add(contentType);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SearchContentType contentType, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public class FakeIndexingAdapter : IContentIndexingAdapter
{
    public string ServiceName => "fake-service";
    public string[] SupportedEntityTypes { get; set; } = new[] { "fake" };
    public int ExtractCallCount { get; private set; }

    public bool CanHandle(string entityType) => SupportedEntityTypes.Contains(entityType, StringComparer.OrdinalIgnoreCase);

    public Task<IEnumerable<SearchDocument>> ExtractDocumentsAsync(object sourceData, CancellationToken cancellationToken = default)
    {
        ExtractCallCount++;
        var json = sourceData?.ToString() ?? string.Empty;
        return Task.FromResult<IEnumerable<SearchDocument>>(new[]
        {
            new SearchDocument
            {
                EntityType = "fake",
                EntityId = Guid.NewGuid(),
                Title = $"Doc from {json}",
                Category = "fake",
                TypeLabel = "Fake",
                UrlPath = "/fake/1",
                Visibility = "public"
            }
        });
    }

    public Task<string> GetCanonicalUrlAsync(object sourceData, CancellationToken cancellationToken = default)
        => Task.FromResult("/fake/1");
}
