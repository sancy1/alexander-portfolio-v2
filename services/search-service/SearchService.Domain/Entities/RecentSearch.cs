namespace SearchService.Domain.Entities;

public class RecentSearch
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string NormalizedQuery { get; set; } = string.Empty;
    public DateTime LastSearchedAt { get; set; } = DateTime.UtcNow;
}
