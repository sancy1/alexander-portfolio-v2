namespace ProfessionalNetworkService.Application.DTOs.Recommendations;

public class MentorDto
{
    public Guid Id { get; set; }
    public PersonDto Person { get; set; } = new();
    public int MentorSince { get; set; }
    public string FocusArea { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
    public string Quote { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}
