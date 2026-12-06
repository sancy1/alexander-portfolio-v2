namespace ProfessionalNetworkService.Domain.Entities.CareerMatrix;

public class LearningGoal
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Icon { get; set; }
    public string? Tone { get; set; }
    public string Status { get; set; } = "in_progress"; // in_progress, completed, planned
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
