namespace ProfessionalNetworkService.Application.DTOs.CareerMatrix;

public class CertificationDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public DateTime IssuedDate { get; set; }
    public string? CredentialUrl { get; set; }
    public string? CredentialId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string? Mark { get; set; }
    public string? Tone { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}
