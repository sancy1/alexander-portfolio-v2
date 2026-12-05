using System.Text.Json;
using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Indexing.Adapters;

public class SkillIndexingAdapter : BaseContentIndexingAdapter
{
    public override string ServiceName => "professional-network-service";
    public override string[] SupportedEntityTypes => new[] { "skill", "Skill", "experience", "Experience", "certification", "Certification" };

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
            var entityType = root.GetProperty("entityType").GetString()?.ToLowerInvariant() ?? "skill";
            var entityId = root.GetProperty("id").GetGuid();
            var title = root.GetProperty("title").GetString() ?? string.Empty;
            var description = root.GetProperty("description").GetString();
            var content = root.GetProperty("content").GetString();
            var slug = root.GetProperty("slug").GetString() ?? string.Empty;
            var category = root.GetProperty("category").GetString() ?? entityType;
            var tags = root.GetProperty("tags").EnumerateArray().Select(t => t.GetString() ?? string.Empty).ToArray();
            var publishedAt = root.GetProperty("publishedAt").GetDateTime();
            var updatedAt = root.GetProperty("updatedAt").GetDateTime();
            var visibility = root.GetProperty("visibility").GetString() ?? "public";
            var popularityScore = root.GetProperty("popularityScore").GetDecimal();

            // Create search document based on entity type
            var typeLabel = entityType switch
            {
                "skill" => "Skill",
                "experience" => "Experience",
                "certification" => "Certification",
                _ => "Career Item"
            };

            var urlPath = entityType switch
            {
                "skill" => $"/career/skills/{slug}",
                "experience" => $"/career/experience/{slug}",
                "certification" => $"/career/certifications/{slug}",
                _ => $"/career/{entityType}/{slug}"
            };

            var iconKey = entityType switch
            {
                "skill" => "skill",
                "experience" => "experience",
                "certification" => "certification",
                _ => "career"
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
            Console.WriteLine($"Error extracting career documents: {ex.Message}");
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
                return await Task.FromResult("/career");
            }
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var entityType = root.GetProperty("entityType").GetString()?.ToLowerInvariant() ?? "skill";
            var slug = root.GetProperty("slug").GetString() ?? string.Empty;
            
            return await Task.FromResult($"/career/{entityType}/{slug}");
        }
        catch
        {
            return await Task.FromResult("/career");
        }
    }
}
