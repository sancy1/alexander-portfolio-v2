// File: ActivityService.Application/Interfaces/IAuthContext.cs
// Purpose: Ambient authenticated-user context for the current request.

namespace ActivityService.Application.Interfaces;

/// <summary>Immutable snapshot of the authenticated caller.</summary>
public sealed record AuthContext(
    Guid UserId,
    string UserType,
    string? Email,
    string? DisplayName,
    bool IsAuthenticated,
    bool IsAdmin)
{
    public static readonly AuthContext Anonymous = new(
        Guid.Empty, string.Empty, null, null, false, false);
}

/// <summary>Scoped accessor for the current request's <see cref="AuthContext"/>.</summary>
public interface IAuthContext
{
    AuthContext Current { get; }
}
