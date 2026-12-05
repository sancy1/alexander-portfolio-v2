using System.Text.Json;
using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Indexing.Adapters;

public class PageIndexingAdapter : BaseContentIndexingAdapter
{
    public override string ServiceName => "landing-page-service";
    public override string[] SupportedEntityTypes => new[] { "page", "Page", "content-section", "ContentSection", "site-config", "SiteConfig" };

    public override async Task<IEnumerable<SearchDocument>> ExtractDocumentsAsync(object sourceData, CancellationToken cancellationToken = default)
    {
        var documents = new List<SearchDocument>();

        try
        {
            // Parse the JSON payload from the outbox
            var json = sourceData.ToString();
            if (string.IsNullOrEmpty(json))
            {
                return documents;
            }

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // Determine entity type
            var entityType = root.GetProperty("entityType").GetString()?.ToLowerInvariant() ?? "page";
            var entityId = root.GetProperty("id").GetGuid();
            var title = root.GetProperty("title").GetString() ?? string.Empty;
            var description = root.GetProperty("description").GetString();
            var content = root.GetProperty("content").GetString();
            var slug = root.GetProperty("slug").GetString() ?? string.Empty;
            var category = root.GetProperty("category").GetString() ?? entityType;
            var tags = root.TryGetProperty("tags", out var tagsElement) 
                ? tagsElement.EnumerateArray().Select(t => t.GetString() ?? string.Empty).ToArray() 
                : Array.Empty<string>();
            var publishedAt = root.GetProperty("publishedAt").GetDateTime();
            var updatedAt = root.GetProperty("updatedAt").GetDateTime();
            var visibility = root.GetProperty("visibility").GetString() ?? "public";
            var popularityScore = root.GetProperty("popularityScore").GetDecimal();

            // Create search document based on entity type
            var typeLabel = entityType switch
            {
                "page" => "Page",
                "content-section" => "Content Section",
                "site-config" => "Site Configuration",
                _ => "Page Content"
            };

            var urlPath = entityType switch
            {
                "page" => $"/{slug}",
                "content-section" => $"/{slug}#section",
                "site-config" => "/",
                _ => $"/{entityType}/{slug}"
            };

            var iconKey = entityType switch
            {
                "page" => "page",
                "content-section" => "section",
                "site-config" => "config",
                _ => "content"
            };

            var searchDoc = CreateSearchDocument(
                entityType: entityType,
                entityId: entityId,
                title: title,
                description: description,
                contentText: content,
                category: category,
                typeLabel: typeLabel,
                urlPath: urlPath,
                iconKey: iconKey,
                keywords: tags,
                tags: tags,
                visibility: visibility,
                publishedAt: publishedAt,
                popularityScore: popularityScore,
                sourceUpdatedAt: updatedAt);

            documents.Add(searchDoc);
        }
        catch (Exception ex)
        {
            // Log error and return empty list
            Console.WriteLine($"Error extracting page documents: {ex.Message}");
        }

        return await Task.FromResult(documents);
    }

    public override async Task<string> GetCanonicalUrlAsync(object sourceData, CancellationToken cancellationToken = default)
    {
        try
        {
            var json = sourceData.ToString();
            if (string.IsNullOrEmpty(json))
            {
                return await Task.FromResult("/");
            }
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var entityType = root.GetProperty("entityType").GetString()?.ToLowerInvariant() ?? "page";
            var slug = root.GetProperty("slug").GetString() ?? string.Empty;
            
            return await Task.FromResult($"/{entityType}/{slug}");
        }
        catch
        {
            return await Task.FromResult("/");
        }
    }
}
