
// File: AuthService.Infrastructure/Security/AdminKeyValidator.cs
// Purpose: Validates admin keys for registration from .env
// Layer: Infrastructure

using Microsoft.Extensions.Options;
using AuthService.Application.Common;
using AuthService.Application.Interfaces.Security;

namespace AuthService.Infrastructure.Security;

public class AdminKeyValidator : IAdminKeyValidator
{
    private readonly AdminKeySettings _settings;

    public AdminKeyValidator(IOptions<AdminKeySettings> settings)
    {
        _settings = settings.Value;
    }

    public bool IsValidAdminKey(string providedKey)
    {
        if (string.IsNullOrWhiteSpace(providedKey))
            return false;

        // Check master key (constant-time comparison to prevent timing attacks)
        if (!string.IsNullOrEmpty(_settings.MasterKey) && FixedTimeEquals(_settings.MasterKey, providedKey))
            return true;

        // Check allowed keys list (constant-time comparison)
        if (_settings.AllowedKeys != null)
        {
            foreach (var allowedKey in _settings.AllowedKeys)
            {
                if (FixedTimeEquals(allowedKey, providedKey))
                    return true;
            }
        }

        return false;
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length) return false;
        var diff = 0;
        for (var i = 0; i < a.Length; i++)
        {
            diff |= a[i] ^ b[i];
        }
        return diff == 0;
    }
}
