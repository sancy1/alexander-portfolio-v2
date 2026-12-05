using SearchService.Application.Interfaces.Indexing;
using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Indexing.Adapters;

public abstract class BaseContentIndexingAdapter : IContentIndexingAdapter
{
    public abstract string ServiceName { get; }
    public abstract string[] SupportedEntityTypes { get; }

    public abstract Task<IEnumerable<SearchDocument>> ExtractDocumentsAsync(object sourceData, CancellationToken cancellationToken = default);
    public abstract Task<string> GetCanonicalUrlAsync(object sourceData, CancellationToken cancellationToken = default);

    public virtual bool CanHandle(string entityType)
    {
        return SupportedEntityTypes.Contains(entityType, StringComparer.OrdinalIgnoreCase);
    }

    protected SearchDocument CreateSearchDocument(
        string entityType,
        Guid entityId,
        string title,
        string? description,
        string? contentText,
        string category,
        string typeLabel,
        string urlPath,
        string? iconKey = null,
        string[]? keywords = null,
        string[]? tags = null,
        string visibility = "public",
        DateTime? publishedAt = null,
        decimal popularityScore = 0,
        DateTime? sourceUpdatedAt = null)
    {
        return new SearchDocument
        {
            EntityType = entityType,
            EntityId = entityId,
            Title = title,
            Description = description,
            ContentText = contentText,
            Category = category,
            TypeLabel = typeLabel,
            UrlPath = urlPath,
            IconKey = iconKey,
            Keywords = keywords,
            Tags = tags,
            Visibility = visibility,
            PublishedAt = publishedAt,
            PopularityScore = popularityScore,
            SourceUpdatedAt = sourceUpdatedAt,
            IndexedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }
}
