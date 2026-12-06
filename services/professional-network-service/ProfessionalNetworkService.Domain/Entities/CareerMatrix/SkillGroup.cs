namespace ProfessionalNetworkService.Domain.Entities.CareerMatrix;

public class SkillGroup
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Skill> Skills { get; set; } = new List<Skill>();
}
