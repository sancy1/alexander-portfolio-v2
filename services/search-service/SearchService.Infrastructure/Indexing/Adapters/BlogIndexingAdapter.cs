using System.Text.Json;
using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Indexing.Adapters;

public class BlogIndexingAdapter : BaseContentIndexingAdapter
{
    public override string ServiceName => "blog-service";
    public override string[] SupportedEntityTypes => new[] { "post", "Post", "blog", "Blog" };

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

            // Extract blog post data
            var postId = root.GetProperty("id").GetGuid();
            var title = root.GetProperty("title").GetString() ?? string.Empty;
            var excerpt = root.GetProperty("excerpt").GetString();
            var content = root.GetProperty("content").GetString();
            var slug = root.GetProperty("slug").GetString() ?? string.Empty;
            var category = root.GetProperty("category").GetString() ?? "blog";
            var tags = root.GetProperty("tags").EnumerateArray().Select(t => t.GetString() ?? string.Empty).ToArray();
            var publishedAt = root.GetProperty("publishedAt").GetDateTime();
            var updatedAt = root.GetProperty("updatedAt").GetDateTime();
            var visibility = root.GetProperty("visibility").GetString() ?? "public";
            var popularityScore = root.GetProperty("popularityScore").GetDecimal();
            var author = root.GetProperty("author").GetString();

            // Create search document
            var searchDoc = CreateSearchDocument(
                entityType: "post",
                entityId: postId,
                title: title,
                description: excerpt,
                contentText: content,
                category: category,
                typeLabel: "Blog Post",
                urlPath: $"/blog/{slug}",
                iconKey: "blog",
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
            Console.WriteLine($"Error extracting blog documents: {ex.Message}");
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
                return await Task.FromResult("/blog");
            }
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var slug = root.GetProperty("slug").GetString() ?? string.Empty;
            return await Task.FromResult($"/blog/{slug}");
        }
        catch
        {
            return await Task.FromResult("/blog");
        }
    }
}
