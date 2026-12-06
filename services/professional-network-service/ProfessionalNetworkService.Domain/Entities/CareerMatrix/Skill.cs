namespace ProfessionalNetworkService.Domain.Entities.CareerMatrix;

public class Skill
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Mark { get; set; } = string.Empty;
    public string Tone { get; set; } = string.Empty;
    public Guid SkillGroupId { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public SkillGroup? SkillGroup { get; set; }
}
