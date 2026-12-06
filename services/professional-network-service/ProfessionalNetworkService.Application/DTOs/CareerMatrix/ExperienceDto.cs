namespace ProfessionalNetworkService.Application.DTOs.CareerMatrix;

public class ExperienceDto
{
    public Guid Id { get; set; }
    public string Role { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public DateTime PeriodStart { get; set; }
    public DateTime? PeriodEnd { get; set; }
    public string? Location { get; set; }
    public string Description { get; set; } = string.Empty;
    public List<string> Bullets { get; set; } = new();
    public List<string> Tags { get; set; } = new();
    public string? Mark { get; set; }
    public string? Tone { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}
