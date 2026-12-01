// filepath: ProjectService.API/Controllers/InterServiceAuth.cs
// layer:    API / Security
// purpose:  Per-consumer inter-service API key resolution (key → caller identity)

using System.Security.Cryptography;
using System.Text;

namespace ProjectService.API.Controllers;

/// <summary>
/// Resolves the caller identity from the presented X-Api-Key. Per-consumer keys
/// (INTER_SERVICE_API_KEY_&lt;SERVICE&gt;) are cryptographically bound to their
/// service identity; the legacy shared INTER_SERVICE_API_KEY yields an empty
/// identity and is accepted during migration.
/// </summary>
public static class InterServiceAuth
{
    private static readonly (string EnvVar, string Identity)[] ConsumerKeys =
    {
        ("INTER_SERVICE_API_KEY_NOTIFICATION", "notification-service"),
        ("INTER_SERVICE_API_KEY_AUTH", "auth-service"),
        ("INTER_SERVICE_API_KEY_RECORD", "record-service"),
        ("INTER_SERVICE_API_KEY_PROJECT", "project-service"),
        ("INTER_SERVICE_API_KEY_BLOG", "blog-service"),
        ("INTER_SERVICE_API_KEY_LANDING", "landing-page-service"),
        ("INTER_SERVICE_API_KEY_AI", "ai-studio"),
        ("INTER_SERVICE_API_KEY_ACTIVITY", "activity-service"),
    };

    /// <summary>
    /// Validates the presented key. Returns true when valid; <paramref name="identity"/>
    /// is the bound consumer identity, or "" for the legacy shared key.
    /// </summary>
    public static bool TryAuthenticate(string? presentedKey, string? legacyKey, out string identity)
    {
        identity = "";
        if (string.IsNullOrEmpty(presentedKey))
        {
            return false;
        }

        foreach (var (envVar, consumer) in ConsumerKeys)
        {
            var expected = Environment.GetEnvironmentVariable(envVar);
            if (string.IsNullOrWhiteSpace(expected))
            {
                continue;
            }
            if (FixedTimeEquals(presentedKey, expected))
            {
                identity = consumer;
                return true;
            }
        }

        if (!string.IsNullOrWhiteSpace(legacyKey) && FixedTimeEquals(presentedKey, legacyKey))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Enforces that a bound-identity caller may only act as its own identity.
    /// Returns the effective consumer to use (bound identity, or the requested
    /// consumer for legacy-key callers). Empty string means rejection.
    /// </summary>
    public static string BindConsumer(string identity, string? requestedConsumer)
    {
        if (identity.Length == 0)
        {
            return requestedConsumer ?? "";
        }
        if (!string.IsNullOrWhiteSpace(requestedConsumer) &&
            !string.Equals(requestedConsumer, identity, StringComparison.Ordinal))
        {
            return "";
        }
        return identity;
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        var aBytes = Encoding.UTF8.GetBytes(a);
        var bBytes = Encoding.UTF8.GetBytes(b);
        return aBytes.Length == bBytes.Length && CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }
}
