namespace ProfessionalNetworkService.Application.DTOs.Recommendations;

public class EndorsementDto
{
    public Guid Id { get; set; }
    public string SkillName { get; set; } = string.Empty;
    public int Score { get; set; }
    public int EndorsementCount { get; set; }
    public DateTime UpdatedAt { get; set; }
}
