// File: ActivityService.API/Security/AuthContextAccessor.cs
// Purpose: Scoped IAuthContext backed by the validated JWT ClaimsPrincipal.

using System.Security.Claims;
using ActivityService.Application.Interfaces;
using Microsoft.AspNetCore.Http;

namespace ActivityService.API.Security;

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
