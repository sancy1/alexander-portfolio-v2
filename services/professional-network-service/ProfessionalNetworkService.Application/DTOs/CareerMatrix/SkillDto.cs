namespace ProfessionalNetworkService.Application.DTOs.CareerMatrix;

public class SkillDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Mark { get; set; } = string.Empty;
    public string Tone { get; set; } = string.Empty;
    public Guid SkillGroupId { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}
