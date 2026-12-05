namespace SearchService.Domain.Entities;

public class SearchClickEvent
{
    public Guid Id { get; set; }
    public Guid SearchEventId { get; set; }
    public Guid DocumentId { get; set; }
    public int? ResultPosition { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public SearchEvent? SearchEvent { get; set; }
    public SearchDocument? Document { get; set; }
}
