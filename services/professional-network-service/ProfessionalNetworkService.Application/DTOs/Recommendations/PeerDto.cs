namespace ProfessionalNetworkService.Application.DTOs.Recommendations;

public class PeerDto
{
    public Guid Id { get; set; }
    public PersonDto Person { get; set; } = new();
    public int ProjectsTogether { get; set; }
    public string Quote { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}
