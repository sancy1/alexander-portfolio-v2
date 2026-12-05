namespace SearchService.Domain.Entities;

using NpgsqlTypes;

public class SearchDocument
{
    public Guid Id { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ContentText { get; set; }
    public string Category { get; set; } = string.Empty;
    public string TypeLabel { get; set; } = string.Empty;
    public string UrlPath { get; set; } = string.Empty;
    public string[]? Keywords { get; set; }
    public string[]? Tags { get; set; }
    public string? IconKey { get; set; }
    public string Visibility { get; set; } = "public";
    public DateTime? PublishedAt { get; set; }
    public decimal PopularityScore { get; set; } = 0;
    public NpgsqlTsVector? SearchVector { get; set; }
    public DateTime? SourceUpdatedAt { get; set; }
    public DateTime IndexedAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
