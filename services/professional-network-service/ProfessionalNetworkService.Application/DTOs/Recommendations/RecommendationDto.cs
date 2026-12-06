namespace ProfessionalNetworkService.Application.DTOs.Recommendations;

public class RecommendationDto
{
    public Guid Id { get; set; }
    public PersonDto Person { get; set; } = new();
    public string Quote { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public bool IsFeatured { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? OptionalUrl { get; set; }
}
