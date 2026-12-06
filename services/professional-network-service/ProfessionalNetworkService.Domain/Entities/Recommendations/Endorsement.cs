using ProfessionalNetworkService.Domain.Entities.CareerMatrix;

namespace ProfessionalNetworkService.Domain.Entities.Recommendations;

public class Endorsement
{
    public Guid Id { get; set; }
    public string SkillName { get; set; } = string.Empty;
    public Guid? SkillId { get; set; } // FK to CareerMatrix.Skill
    public int Score { get; set; } // 0-100
    public int EndorsementCount { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    public Skill? Skill { get; set; }
}
