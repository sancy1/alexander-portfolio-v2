namespace SearchService.Domain.Entities;

public class SearchSynonym
{
    public Guid Id { get; set; }
    public string Term { get; set; } = string.Empty;
    public string[] Synonyms { get; set; } = Array.Empty<string>();
    public string? Category { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
