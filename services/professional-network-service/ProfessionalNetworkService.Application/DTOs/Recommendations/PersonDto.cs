namespace ProfessionalNetworkService.Application.DTOs.Recommendations;

public class PersonDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? Company { get; set; }
    public string? AvatarUrl { get; set; }
    public string? LinkedInUrl { get; set; }
}
