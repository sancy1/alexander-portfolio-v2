// File: RecordService.API/DTOs/ProfileUpdateRequest.cs
// layer:    API / DTOs
// purpose:  Request body for PATCH /api/v1/profiles/me — all fields optional.

namespace RecordService.API.DTOs;

public sealed class ProfileUpdateRequest
{
    public string? Username { get; set; }
    public string? DisplayName { get; set; }
    public string? FullName { get; set; }
    public string? JobTitle { get; set; }
    public string? Headline { get; set; }
    public string? Tagline { get; set; }
    public string? Bio { get; set; }
    public string? Phone { get; set; }
    public string? Location { get; set; }
    public string? Website { get; set; }
    public string? SocialLinks { get; set; }
    public string? ContactEmail { get; set; }
    public bool? IsAvailable { get; set; }
}
