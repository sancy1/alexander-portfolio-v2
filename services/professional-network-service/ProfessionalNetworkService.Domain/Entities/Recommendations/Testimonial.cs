namespace ProfessionalNetworkService.Domain.Entities.Recommendations;

public class Testimonial
{
    public Guid Id { get; set; }
    public Guid PersonId { get; set; }
    public int Rating { get; set; } // 1-5
    public string Body { get; set; } = string.Empty;
    public string Status { get; set; } = "published"; // published, draft
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Person? Person { get; set; }
}
