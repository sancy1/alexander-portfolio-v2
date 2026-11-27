
// File: services/auth-service/AuthService.Application/DTOs/Requests/UpdateAdminProfileRequest.cs 

namespace AuthService.Application.DTOs.Requests;

public class UpdateAdminProfileRequest
{
    public string? Username { get; set; }
    public string? Email { get; set; }
}