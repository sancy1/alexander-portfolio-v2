// File: AuthService.Application/Interfaces/Security/ILoginLockoutService.cs
// Purpose: Per-account brute-force protection for password logins
// Layer: Application

namespace AuthService.Application.Interfaces.Security;

/// <summary>
/// Tracks failed login attempts per account and enforces a temporary lockout.
/// Complements IP-based rate limiting, which is bypassable via distributed IPs.
/// </summary>
public interface ILoginLockoutService
{
    /// <summary>Returns true when the account is currently locked out.</summary>
    Task<bool> IsLockedAsync(string accountKey);

    /// <summary>Records a failed attempt; locks the account after the threshold.</summary>
    Task RecordFailureAsync(string accountKey);

    /// <summary>Clears failure state after a successful login.</summary>
    Task ResetAsync(string accountKey);
}
