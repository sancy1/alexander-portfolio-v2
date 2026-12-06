namespace ProfessionalNetworkService.Domain.Entities.Recommendations;

public class Peer
{
    public Guid Id { get; set; }
    public Guid PersonId { get; set; }
    public int ProjectsTogether { get; set; }
    public string Quote { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public string Status { get; set; } = "published"; // published, draft
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Person? Person { get; set; }
}
