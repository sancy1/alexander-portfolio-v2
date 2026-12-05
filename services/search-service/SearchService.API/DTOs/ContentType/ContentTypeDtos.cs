namespace SearchService.API.DTOs.ContentType;

public class ContentTypeResponse
{
    public Guid Id { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string TypeLabel { get; set; } = string.Empty;
    public string? IconKey { get; set; }
    public string? UrlPattern { get; set; }
    public bool IsActive { get; set; }
    public DateTime RegisteredAt { get; set; }
}

public class RegisterContentTypeRequest
{
    public string ServiceName { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string TypeLabel { get; set; } = string.Empty;
    public string? IconKey { get; set; }
    public string? UrlPattern { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UpdateContentTypeRequest
{
    public string? Category { get; set; }
    public string? TypeLabel { get; set; }
    public string? IconKey { get; set; }
    public string? UrlPattern { get; set; }
    public bool? IsActive { get; set; }
}
