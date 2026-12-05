using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Services;

public class SuggestionService
{
    public IEnumerable<string> GenerateSuggestions(string query, IEnumerable<SearchDocument> documents, int limit = 10)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
        {
            return Enumerable.Empty<string>();
        }

        var suggestions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Add title suggestions
        foreach (var doc in documents)
        {
            if (doc.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                suggestions.Add(doc.Title);
            }

            // Add keyword suggestions
            if (doc.Keywords != null)
            {
                foreach (var keyword in doc.Keywords)
                {
                    if (keyword.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        suggestions.Add(keyword);
                    }
                }
            }

            // Add tag suggestions
            if (doc.Tags != null)
            {
                foreach (var tag in doc.Tags)
                {
                    if (tag.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        suggestions.Add(tag);
                    }
                }
            }
        }

        return suggestions
            .OrderBy(s => s)
            .Take(limit);
    }

    public IEnumerable<string> GenerateTypoCorrections(string query, IEnumerable<string> dictionary, int maxDistance = 2)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Enumerable.Empty<string>();
        }

        var corrections = new List<string>();

        foreach (var word in dictionary)
        {
            var distance = LevenshteinDistance(query, word);
            if (distance <= maxDistance && distance > 0)
            {
                corrections.Add(word);
            }
        }

        return corrections
            .OrderBy(c => LevenshteinDistance(query, c))
            .Take(5);
    }

    private int LevenshteinDistance(string s, string t)
    {
        var n = s.Length;
        var m = t.Length;
        var d = new int[n + 1, m + 1];

        for (var i = 0; i <= n; i++)
        {
            d[i, 0] = i;
        }

        for (var j = 0; j <= m; j++)
        {
            d[0, j] = j;
        }

        for (var i = 1; i <= n; i++)
        {
            for (var j = 1; j <= m; j++)
            {
                var cost = (s[i - 1] == t[j - 1]) ? 0 : 1;
                d[i, j] = Math.Min(
                    Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                    d[i - 1, j - 1] + cost);
            }
        }

        return d[n, m];
    }
}
