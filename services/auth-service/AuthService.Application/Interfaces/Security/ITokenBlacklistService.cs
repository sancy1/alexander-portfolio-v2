// File: AuthService.Application/Interfaces/Security/ITokenBlacklistService.cs
namespace AuthService.Application.Interfaces.Security;

public interface ITokenBlacklistService
{
    Task BlacklistTokenAsync(string token);
    Task<bool> IsTokenBlacklistedAsync(string token);

    /// <summary>
    /// Revokes ALL tokens issued for a user before now (e.g. after password change).
    /// </summary>
    Task RevokeUserTokensAsync(Guid userId);

    /// <summary>
    /// Returns true when the user's tokens were revoked after the given issue time.
    /// </summary>
    Task<bool> IsUserTokenRevokedAsync(Guid userId, DateTime tokenIssuedAtUtc);
}