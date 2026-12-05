namespace SearchService.Domain.Entities;

public class SearchEvent
{
    public Guid Id { get; set; }
    public string? SessionId { get; set; }
    public Guid? UserId { get; set; }
    public string NormalizedQuery { get; set; } = string.Empty;
    public string? CategoryFilter { get; set; }
    public int? ResultCount { get; set; }
    public int? SearchDurationMs { get; set; }
    public bool FuzzyFallbackUsed { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
