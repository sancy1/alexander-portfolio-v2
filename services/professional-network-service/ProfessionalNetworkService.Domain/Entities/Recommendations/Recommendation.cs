namespace ProfessionalNetworkService.Domain.Entities.Recommendations;

public class Recommendation
{
    public Guid Id { get; set; }
    public Guid PersonId { get; set; }
    public string Quote { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty; // Work, Projects, Mentors
    public bool IsFeatured { get; set; } = false;
    public string Status { get; set; } = "pending"; // pending, approved, rejected
    public string? SubmittedByUserId { get; set; } // For user-submitted recommendations
    public string? OptionalUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Person? Person { get; set; }
}
