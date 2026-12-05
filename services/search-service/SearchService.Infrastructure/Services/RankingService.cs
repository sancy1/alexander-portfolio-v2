using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Services;

public class RankingService
{
    public decimal CalculateRankScore(SearchDocument document, string query)
    {
        var score = 0m;

        // Title match (highest weight)
        if (document.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            score += 10m;
        }

        // Description match
        if (document.Description?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)
        {
            score += 5m;
        }

        // Content match
        if (document.ContentText?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)
        {
            score += 3m;
        }

        // Keyword match
        if (document.Keywords?.Any(k => k.Contains(query, StringComparison.OrdinalIgnoreCase)) == true)
        {
            score += 4m;
        }

        // Tag match
        if (document.Tags?.Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase)) == true)
        {
            score += 3m;
        }

        // Popularity score (0-1)
        score += document.PopularityScore * 2m;

        // Recency boost (newer content gets higher score)
        if (document.PublishedAt.HasValue)
        {
            var daysSincePublished = (DateTime.UtcNow - document.PublishedAt.Value).TotalDays;
            var recencyBoost = Math.Max(0, 1 - (daysSincePublished / 365)); // Decays over 1 year
            score += (decimal)recencyBoost * 1m;
        }

        return score;
    }

    public IEnumerable<SearchDocument> RankDocuments(IEnumerable<SearchDocument> documents, string query)
    {
        return documents
            .Select(d => new { Document = d, Score = CalculateRankScore(d, query) })
            .OrderByDescending(x => x.Score)
            .Select(x => x.Document);
    }
}
