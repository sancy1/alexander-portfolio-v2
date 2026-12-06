namespace ProfessionalNetworkService.Domain.Entities.Recommendations;

public class Mentor
{
    public Guid Id { get; set; }
    public Guid PersonId { get; set; }
    public int MentorSince { get; set; } // Year
    public string FocusArea { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
    public string Quote { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public string Status { get; set; } = "published"; // published, draft
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Person? Person { get; set; }
}
