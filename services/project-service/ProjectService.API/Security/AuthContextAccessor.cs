// File: ProjectService.API/Security/AuthContextAccessor.cs
// Purpose: Scoped IAuthContext backed by the validated JWT ClaimsPrincipal (S04).
// Layer: API

using System.Security.Claims;
using ProjectService.Application.Interfaces;
using Microsoft.AspNetCore.Http;

namespace ProjectService.API.Security;

/// <summary>
/// Reads the authenticated user from <see cref="HttpContext.User"/>.
/// Claim mapping mirrors auth-service JwtGenerator:
///   NameIdentifier = user Guid, Name = display name, Email = email,
///   Role = Admin|User, type = admin|user, provider = google|github|...
/// </summary>
public sealed class AuthContextAccessor : IAuthContext
{
    private readonly IHttpContextAccessor _http;

    public AuthContextAccessor(IHttpContextAccessor http) => _http = http;

    public AuthContext Current
    {
        get
        {
            var user = _http.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true)
            {
                return AuthContext.Anonymous;
            }

            var idClaim = user.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? user.FindFirstValue("sub");
            if (!Guid.TryParse(idClaim, out var userId) || userId == Guid.Empty)
            {
                return AuthContext.Anonymous;
            }

            // "type" claim is authoritative (admin|user); fall back to Role.
            var userType = user.FindFirstValue("type")
                        ?? user.FindFirstValue(ClaimTypes.Role)
                        ?? string.Empty;
            var isAdmin = string.Equals(userType, "admin", StringComparison.OrdinalIgnoreCase)
                       || user.IsInRole("Admin");

            return new AuthContext(
                UserId: userId,
                UserType: userType.ToLowerInvariant(),
                Email: user.FindFirstValue(ClaimTypes.Email)
                    ?? user.FindFirstValue("email"),
                DisplayName: user.FindFirstValue(ClaimTypes.Name)
                    ?? user.FindFirstValue("name"),
                IsAuthenticated: true,
                IsAdmin: isAdmin);
        }
    }
}
