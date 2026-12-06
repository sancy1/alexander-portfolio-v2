namespace ProfessionalNetworkService.Application.DTOs.CareerMatrix;

public class LearningGoalDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Icon { get; set; }
    public string? Tone { get; set; }
    public string Status { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}
