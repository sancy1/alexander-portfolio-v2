namespace ProfessionalNetworkService.Application.DTOs.CareerMatrix;

public class SkillGroupDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public List<SkillDto> Skills { get; set; } = new();
}
