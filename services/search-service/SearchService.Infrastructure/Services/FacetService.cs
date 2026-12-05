using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Services;

public class FacetService
{
    public Dictionary<string, int> CalculateFacets(IEnumerable<SearchDocument> documents)
    {
        return documents
            .GroupBy(d => d.Category)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public Dictionary<string, int> CalculateTypeFacets(IEnumerable<SearchDocument> documents)
    {
        return documents
            .GroupBy(d => d.TypeLabel)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public Dictionary<string, int> CalculateTagFacets(IEnumerable<SearchDocument> documents, int maxTags = 20)
    {
        var tagCounts = new Dictionary<string, int>();

        foreach (var doc in documents)
        {
            if (doc.Tags != null)
            {
                foreach (var tag in doc.Tags)
                {
                    if (tagCounts.ContainsKey(tag))
                    {
                        tagCounts[tag]++;
                    }
                    else
                    {
                        tagCounts[tag] = 1;
                    }
                }
            }
        }

        return tagCounts
            .OrderByDescending(kvp => kvp.Value)
            .Take(maxTags)
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
    }
}
