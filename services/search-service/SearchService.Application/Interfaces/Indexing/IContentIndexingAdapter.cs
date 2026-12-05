using SearchService.Domain.Entities;

namespace SearchService.Application.Interfaces.Indexing;

/// <summary>
/// Interface for content indexing adapters.
/// Each service that wants to make its content searchable must implement this interface.
/// </summary>
public interface IContentIndexingAdapter
{
    /// <summary>
    /// The name of the service this adapter belongs to.
    /// </summary>
    string ServiceName { get; }

    /// <summary>
    /// The entity types this adapter supports.
    /// </summary>
    string[] SupportedEntityTypes { get; }

    /// <summary>
    /// Extracts search documents from source data.
    /// </summary>
    /// <param name="sourceData">The source data from the service.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Collection of search documents.</returns>
    Task<IEnumerable<SearchDocument>> ExtractDocumentsAsync(object sourceData, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the canonical URL for a document.
    /// </summary>
    /// <param name="sourceData">The source data from the service.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The canonical URL path.</returns>
    Task<string> GetCanonicalUrlAsync(object sourceData, CancellationToken cancellationToken = default);

    /// <summary>
    /// Determines if this adapter can handle the given entity type.
    /// </summary>
    /// <param name="entityType">The entity type to check.</param>
    /// <returns>True if this adapter supports the entity type.</returns>
    bool CanHandle(string entityType);
}
