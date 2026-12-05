namespace SearchService.Domain.Entities;

public class SearchContentType
{
    public Guid Id { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string TypeLabel { get; set; } = string.Empty;
    public string? IconKey { get; set; }
    public string? UrlPattern { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
