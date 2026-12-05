namespace SearchService.Domain.Entities;

public class SearchIndexOutbox
{
    public Guid Id { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string Operation { get; set; } = string.Empty; // 'create', 'update', 'delete'
    public int PayloadVersion { get; set; } = 1;
    public string? Payload { get; set; }
    public string Status { get; set; } = "pending"; // 'pending', 'processing', 'completed', 'failed'
    public int RetryCount { get; set; } = 0;
    public int MaxRetries { get; set; } = 3;
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
