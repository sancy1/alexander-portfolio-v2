// File: ProjectService.Application/Interfaces/IAuthContext.cs
// Purpose: Ambient authenticated-user context for the current request (S04).
//          Claims come from the validated JWT only — never from client input.
// Layer: Application

namespace ProjectService.Application.Interfaces;

/// <summary>Immutable snapshot of the authenticated caller.</summary>
public sealed record AuthContext(
    Guid UserId,
    string UserType,   // "admin" | "user" (from JWT "type" claim, fallback Role)
    string? Email,
    string? DisplayName,
    bool IsAuthenticated,
    bool IsAdmin)
{
    /// <summary>Anonymous context used when no valid JWT is present.</summary>
    public static readonly AuthContext Anonymous = new(
        Guid.Empty, string.Empty, null, null, false, false);
}

/// <summary>
/// Scoped accessor for the current request's <see cref="AuthContext"/>.
/// Authorization handlers and services must use this instead of reading
/// HttpContext claims directly.
/// </summary>
public interface IAuthContext
{
    /// <summary>The authenticated caller, or <see cref="AuthContext.Anonymous"/>.</summary>
    AuthContext Current { get; }
}
