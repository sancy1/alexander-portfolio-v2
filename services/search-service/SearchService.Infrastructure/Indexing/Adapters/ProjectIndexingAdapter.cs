using System.Text.Json;
using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Indexing.Adapters;

public class ProjectIndexingAdapter : BaseContentIndexingAdapter
{
    public override string ServiceName => "project-service";
    public override string[] SupportedEntityTypes => new[] { "project", "Project" };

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

            // Extract project data
            var projectId = root.GetProperty("id").GetGuid();
            var title = root.GetProperty("title").GetString() ?? string.Empty;
            var description = root.GetProperty("description").GetString();
            var content = root.GetProperty("content").GetString();
            var slug = root.GetProperty("slug").GetString() ?? string.Empty;
            var category = root.GetProperty("category").GetString() ?? "project";
            var tags = root.GetProperty("tags").EnumerateArray().Select(t => t.GetString() ?? string.Empty).ToArray();
            var technologies = root.GetProperty("technologies").EnumerateArray().Select(t => t.GetString() ?? string.Empty).ToArray();
            var publishedAt = root.GetProperty("publishedAt").GetDateTime();
            var updatedAt = root.GetProperty("updatedAt").GetDateTime();
            var visibility = root.GetProperty("visibility").GetString() ?? "public";
            var popularityScore = root.GetProperty("popularityScore").GetDecimal();

            // Create search document
            var searchDoc = CreateSearchDocument(
                entityType: "project",
                entityId: projectId,
                title: title,
                description: description,
                contentText: content,
                category: category,
                typeLabel: "Project",
                urlPath: $"/projects/{slug}",
                iconKey: "project",
                keywords: technologies,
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
            Console.WriteLine($"Error extracting project documents: {ex.Message}");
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
                return await Task.FromResult("/projects");
            }
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var slug = root.GetProperty("slug").GetString() ?? string.Empty;
            return await Task.FromResult($"/projects/{slug}");
        }
        catch
        {
            return await Task.FromResult("/projects");
        }
    }
}
