namespace ProfessionalNetworkService.Application.DTOs.Recommendations;

public class TestimonialDto
{
    public Guid Id { get; set; }
    public PersonDto Person { get; set; } = new();
    public int Rating { get; set; }
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
