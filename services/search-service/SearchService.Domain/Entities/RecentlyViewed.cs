namespace SearchService.Domain.Entities;

public class RecentlyViewed
{
    public Guid Id { get; set; }
    public Guid? UserId { get; set; }
    public string? SessionId { get; set; }
    public Guid DocumentId { get; set; }
    public DateTime ViewedAt { get; set; } = DateTime.UtcNow;

    public SearchDocument? Document { get; set; }
}
