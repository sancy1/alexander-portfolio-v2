using SearchService.Domain.Entities;
using SearchService.Infrastructure.Services;
using Xunit;

namespace SearchService.Tests;

public class SuggestionServiceTests
{
    private readonly SuggestionService _service = new();

    [Fact]
    public void GenerateSuggestions_ReturnsEmpty_ForShortQuery()
    {
        var docs = new[] { new SearchDocument { Title = "Hello World" } };

        var result = _service.GenerateSuggestions("a", docs);

        Assert.Empty(result);
    }

    [Fact]
    public void GenerateSuggestions_MatchesTitle()
    {
        var docs = new[]
        {
            new SearchDocument { Title = "Hello World" },
            new SearchDocument { Title = "Goodbye" }
        };

        var result = _service.GenerateSuggestions("hello", docs).ToList();

        Assert.Contains("Hello World", result);
        Assert.DoesNotContain("Goodbye", result);
    }

    [Fact]
    public void GenerateSuggestions_MatchesKeywordsAndTags()
    {
        var docs = new[]
        {
            new SearchDocument
            {
                Title = "Doc",
                Keywords = new[] { "dotnet", "csharp" },
                Tags = new[] { "backend" }
            }
        };

        var result = _service.GenerateSuggestions("dot", docs).ToList();

        Assert.Contains("dotnet", result);
    }

    [Fact]
    public void GenerateSuggestions_RespectsLimit()
    {
        var docs = Enumerable.Range(0, 20)
            .Select(i => new SearchDocument { Title = $"hello item {i}" })
            .ToArray();

        var result = _service.GenerateSuggestions("hello", docs, limit: 5).ToList();

        Assert.True(result.Count <= 5);
    }

    [Fact]
    public void GenerateTypoCorrections_FindsCloseMatches()
    {
        var dictionary = new[] { "hello", "world", "help" };

        var result = _service.GenerateTypoCorrections("helo", dictionary).ToList();

        Assert.Contains("hello", result);
        Assert.Contains("help", result);
    }

    [Fact]
    public void GenerateTypoCorrections_ExcludesExactMatch()
    {
        var dictionary = new[] { "hello" };

        var result = _service.GenerateTypoCorrections("hello", dictionary);

        Assert.Empty(result);
    }
}
