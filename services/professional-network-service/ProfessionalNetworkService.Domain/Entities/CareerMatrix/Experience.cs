namespace ProfessionalNetworkService.Domain.Entities.CareerMatrix;

public class Experience
{
    public Guid Id { get; set; }
    public string Role { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public DateTime PeriodStart { get; set; }
    public DateTime? PeriodEnd { get; set; }
    public string? Location { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Bullets { get; set; } // JSON array of bullet points
    public string? Tags { get; set; } // JSON array of technology tags
    public string? Mark { get; set; }
    public string? Tone { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
