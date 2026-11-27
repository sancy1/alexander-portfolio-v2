// File: AuthService.Domain/Entities/EventRoute.cs
// Purpose: Domain entity for dynamic event routing configuration
// Layer: Domain

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;

namespace AuthService.Domain.Entities;

[Table("EventRoutes")]
public class EventRoute
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(100)]
    public string EventType { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string TargetService { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string TargetEndpoint { get; set; } = string.Empty;

    [MaxLength(10)]
    public string HttpMethod { get; set; } = "POST";

    [Column(TypeName = "jsonb")]
    public string Headers { get; set; } = "{}";

    public int RetryCount { get; set; } = 3;

    public int TimeoutSeconds { get; set; } = 30;

    public bool IsActive { get; set; } = true;

    public int Priority { get; set; } = 0;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(100)]
    public string? CreatedBy { get; set; }

    // Helper methods
    public Dictionary<string, string> GetHeaders()
    {
        if (string.IsNullOrWhiteSpace(Headers) || Headers == "{}")
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            return JsonSerializer.Deserialize<Dictionary<string, string>>(Headers, options)
                ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }
}