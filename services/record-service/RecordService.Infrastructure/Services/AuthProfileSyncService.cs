// File: RecordService.Infrastructure/Services/AuthProfileSyncService.cs
// layer:    Infrastructure / Services
// purpose:  F2 — keep auth-service SocialUser in sync when the owner edits the
//           community record via PATCH /profiles/me. Best-effort: failures are
//           logged, never block the record write (auth remains authoritative;
//           its profile_updated event re-syncs record_members).

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace RecordService.Infrastructure.Services;

/// <summary>Forwards community-record profile edits to auth-service.</summary>
public sealed class AuthProfileSyncService
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<AuthProfileSyncService> _logger;

    public AuthProfileSyncService(IHttpClientFactory httpFactory, ILogger<AuthProfileSyncService> logger)
    {
        _httpFactory = httpFactory;
        _logger = logger;
    }

    /// <summary>Push the changed fields to auth-service. No-op without a token.</summary>
    public async Task SyncAsync(ProfileUpdate update, string? bearerToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(bearerToken)) return;

        object? socialLinks = null;
        if (update.SocialLinks is not null)
        {
            try { socialLinks = JsonSerializer.Deserialize<JsonElement>(update.SocialLinks); }
            catch (JsonException) { /* validated upstream; skip on parse failure */ }
        }

        var body = new
        {
            fullName = update.FullName,
            jobTitle = update.JobTitle,
            headline = update.Headline,
            tagline = update.Tagline,
            bio = update.Bio,
            phone = update.Phone,
            location = update.Location,
            website = update.Website,
            socialLinks,
            username = update.Username,
            contactEmail = update.ContactEmail,
            isAvailable = update.IsAvailable,
        };

        try
        {
            var client = _httpFactory.CreateClient("auth-service");
            using var req = new HttpRequestMessage(HttpMethod.Put, "/api/v1/auth/users/public-profile");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
            req.Content = JsonContent.Create(body);

            using var resp = await client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("auth-service profile sync returned {Status}", (int)resp.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "auth-service profile sync failed");
        }
    }
}
