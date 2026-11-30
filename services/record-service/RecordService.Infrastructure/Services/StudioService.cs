// File: RecordService.Infrastructure/Services/StudioService.cs
// layer:    Infrastructure / Services
// purpose:  Portfolio Studio — AI generation of section entries via ai-studio
//           assist actions (portfolio_section / portfolio_full) and atomic
//           publish through EntryService.ReplaceSectionAsync.

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RecordService.Domain.Entities;
using RecordService.Infrastructure.Persistence;
using RecordService.Infrastructure.Resilience;
using RecordService.Infrastructure.Services;

namespace RecordService.Infrastructure.Services;

/// <summary>AI-assisted portfolio content generation and publishing.</summary>
public sealed class StudioService
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly EntryService _entries;
    private readonly ProfileService _profiles;
    private readonly AppDbContext _db;
    private readonly ILogger<StudioService> _logger;

    public StudioService(
        IHttpClientFactory httpFactory,
        EntryService entries,
        ProfileService profiles,
        AppDbContext db,
        ILogger<StudioService> logger)
    {
        _httpFactory = httpFactory;
        _entries = entries;
        _profiles = profiles;
        _db = db;
        _logger = logger;
    }

    /// <summary>Generate candidate entries for one section. Returns parsed entries (not persisted).</summary>
    public async Task<StudioGenerateResult> GenerateSectionAsync(
        Guid memberId, string section, string brief, string? bearerToken, CancellationToken ct = default)
    {
        if (!EntryService.Sections.Contains(section))
            return StudioGenerateResult.Fail("unknown_section", $"Unknown section '{section}'.");
        if (string.IsNullOrWhiteSpace(brief) || brief.Length > 4000)
            return StudioGenerateResult.Fail("invalid_brief", "Brief must be 1-4000 characters.");
        if (!await IsActiveMemberAsync(memberId, ct))
            return StudioGenerateResult.Fail("account_inactive", "Account is not active.");

        var content = $"Section: {section}\n\nWriter brief:\n{brief.Trim()}";
        var proposal = await CallAssistAsync("portfolio_section", content, bearerToken, ct);
        if (proposal is null)
            return StudioGenerateResult.Fail("ai_unavailable", "AI generation is unavailable right now.");

        var entries = ParseEntries(proposal, maxEntries: 12);
        if (entries.Count == 0)
            return StudioGenerateResult.Fail("empty_generation", "The model returned no usable entries.");

        _logger.LogInformation("Studio generated {Count} entries for member {MemberId} section {Section}",
            entries.Count, memberId, section);
        return StudioGenerateResult.Ok(entries);
    }

    /// <summary>Per-section entry caps from the community-record spec.</summary>
    private static readonly IReadOnlyDictionary<string, int> SectionCaps =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["about"] = 6, ["projects"] = 6, ["interest"] = 5, ["resume"] = 6,
            ["experience"] = 6, ["technology"] = 6, ["awards"] = 5,
            ["certifications"] = 5, ["contact"] = 5, ["now"] = 1
        };

    /// <summary>Generate a full portfolio draft (all sections). Returns section → entries map.</summary>
    public async Task<StudioGenerateResult> GenerateFullAsync(
        Guid memberId, StudioBrief brief, string? bearerToken, CancellationToken ct = default)
    {
        if (brief is null || (string.IsNullOrWhiteSpace(brief.CurrentRole) && string.IsNullOrWhiteSpace(brief.KeySkills)))
            return StudioGenerateResult.Fail("invalid_brief", "Current role and key skills are required.");

        var profile = await _profiles.GetByMemberIdAsync(memberId, ct);
        if (profile is null || profile.Member.Status != "active")
            return StudioGenerateResult.Fail("account_inactive", "Account is not active.");
        var summary = $"displayName={profile.Member.DisplayName}; headline={profile.Member.Headline}; " +
              $"bio={profile.Member.Bio}; location={profile.Member.Location}; " +
              $"website={profile.Member.Website}";

        var content = ComposeBrief(summary, brief);
        var proposal = await CallAssistAsync("portfolio_full", content, bearerToken, ct);
        if (proposal is null)
            return StudioGenerateResult.Fail("ai_unavailable", "AI generation is unavailable right now.");

        var sections = ParseFull(proposal);
        if (sections.Count == 0)
            return StudioGenerateResult.Fail("empty_generation", "The model returned no usable sections.");

        _logger.LogInformation("Studio generated full portfolio for member {MemberId}: {Sections} sections",
            memberId, sections.Count);
        return StudioGenerateResult.Ok(sections);
    }

    /// <summary>
    /// Publish a full generated portfolio atomically: profile fields + every section
    /// commit in ONE transaction — any failure rolls back everything (F-09).
    /// </summary>
    public async Task<(bool Ok, string? Error)> PublishFullAsync(
        Guid memberId, StudioPublish payload, CancellationToken ct = default)
    {
        var wantsProfile = !string.IsNullOrWhiteSpace(payload.Headline) || !string.IsNullOrWhiteSpace(payload.Bio);
        var sectionDrafts = payload.Sections
            .ToDictionary(kv => kv.Key, kv => (IReadOnlyList<EntryService.EntryDraft>)kv.Value, StringComparer.Ordinal);

        string? failure = null;
        try
        {
            await _db.Database.ExecuteInResilientTransactionAsync(async () =>
            {
                if (wantsProfile)
                {
                    var res = await _profiles.UpdateProfileCoreAsync(memberId,
                        new ProfileUpdate(Headline: payload.Headline, Bio: payload.Bio), ct);
                    if (res.Member is null)
                    {
                        failure = res.Error ?? "profile_update_failed";
                        throw new PublishAbortedException();
                    }
                }

                if (sectionDrafts.Count > 0)
                {
                    foreach (var (section, drafts) in sectionDrafts)
                    {
                        if (!await _entries.CanWriteSectionAsync(memberId, section, drafts, ct))
                        {
                            failure = $"section_rejected:{section}";
                            throw new PublishAbortedException();
                        }
                        await _entries.ReplaceSectionCoreAsync(memberId, section, drafts, ct);
                    }
                }

                await _db.SaveChangesAsync(ct);
            }, ct);
        }
        catch (PublishAbortedException)
        {
            return (false, failure);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Studio full publish failed for member {MemberId}", memberId);
            return (false, "publish_failed");
        }

        var m = await _profiles.GetByMemberIdAsync(memberId, ct);
        if (m is not null)
            await _profiles.InvalidateAsync(m.Member.Username, ct);

        return (true, null);
    }

    private async Task<bool> IsActiveMemberAsync(Guid memberId, CancellationToken ct)
        => await _db.RecordMembers.AnyAsync(m => m.Id == memberId && m.Status == "active", ct);

    private sealed class PublishAbortedException : Exception;

    private static string ComposeBrief(string profileSummary, StudioBrief b)
    {
        var lines = new List<string> { "Member profile summary:", profileSummary, "" };
        void Add(string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value)) lines.Add($"{label}: {value.Trim()}");
        }
        Add("Full name", b.FullName);
        Add("Current role", b.CurrentRole);
        Add("Years of experience", b.YearsOfExperience);
        Add("Company or school", b.CompanyOrSchool);
        Add("Location", b.Location);
        Add("Key skills", b.KeySkills);
        Add("Projects built", b.ProjectsBuilt);
        Add("Achievements and awards", b.Achievements);
        Add("Education", b.Education);
        Add("Interests", b.Interests);
        Add("What are you working on right now", b.Now);
        Add("Tone", b.Tone);
        Add("Audience", b.Audience);
        Add("Notes", b.Notes);
        return string.Join('\n', lines);
    }

    /// <summary>Publish generated entries into a section atomically.</summary>
    public async Task<bool> PublishSectionAsync(
        Guid memberId, string section, IReadOnlyList<EntryService.EntryDraft> drafts,
        CancellationToken ct = default)
    {
        var ok = await _entries.ReplaceSectionAsync(memberId, section, drafts, ct);
        if (ok)
        {
            var member = await _profiles.GetByMemberIdAsync(memberId, ct);
            if (member is not null)
                await _profiles.InvalidateAsync(member.Member.NormalizedUsername ?? string.Empty, ct);
        }
        return ok;
    }

    // ------------------------------------------------------------------

    private async Task<string?> CallAssistAsync(
        string action, string content, string? bearerToken, CancellationToken ct)
    {
        try
        {
            var client = _httpFactory.CreateClient("ai-studio");
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/ai/assist");
            if (!string.IsNullOrWhiteSpace(bearerToken))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
            req.Content = JsonContent.Create(new { action, content, audience = "developers and recruiters" });

            using var resp = await client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("ai-studio assist {Action} returned {Status}", action, (int)resp.StatusCode);
                return null;
            }

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if (doc.RootElement.TryGetProperty("proposal", out var p) && p.ValueKind == JsonValueKind.String)
                return p.GetString();
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ai-studio assist {Action} call failed", action);
            return null;
        }
    }

    /// <summary>Parse a JSON array of entry objects, tolerating markdown fences.</summary>
    private static List<EntryService.EntryDraft> ParseEntries(string proposal, int maxEntries)
    {
        var json = StripFences(proposal);
        var result = new List<EntryService.EntryDraft>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return result;
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (result.Count >= maxEntries) break;
                var draft = ToDraft(el);
                if (draft is not null) result.Add(draft);
            }
        }
        catch (JsonException)
        {
            // fall through — empty result
        }
        return result;
    }

    /// <summary>Parse a JSON object mapping section → array of entries.</summary>
    private static Dictionary<string, List<EntryService.EntryDraft>> ParseFull(string proposal)
    {
        var result = new Dictionary<string, List<EntryService.EntryDraft>>(StringComparer.Ordinal);
        var json = StripFences(proposal);
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return result;
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                var section = prop.Name.Trim().ToLowerInvariant();
                if (!EntryService.Sections.Contains(section)) continue;
                if (prop.Value.ValueKind != JsonValueKind.Array) continue;
                var cap = SectionCaps.TryGetValue(section, out var c) ? c : 30;
                var list = new List<EntryService.EntryDraft>();
                foreach (var el in prop.Value.EnumerateArray())
                {
                    if (list.Count >= cap) break;
                    var draft = ToDraft(el);
                    if (draft is not null) list.Add(draft);
                }
                if (list.Count > 0) result[section] = list;
            }
        }
        catch (JsonException)
        {
            // fall through — empty result
        }
        return result;
    }

    private static EntryService.EntryDraft? ToDraft(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        var title = el.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String
            ? t.GetString() : null;
        if (string.IsNullOrWhiteSpace(title)) return null;

        string? Str(string name) =>
            el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String
                ? p.GetString() : null;

        string? extra = null;
        if (el.TryGetProperty("extra", out var ex) && ex.ValueKind == JsonValueKind.Object)
        {
            var raw = ex.GetRawText();
            // Bound AI-supplied extras the same way user input is bounded (F-06).
            if (System.Text.Encoding.UTF8.GetByteCount(raw) <= 64 * 1024)
                extra = raw;
        }

        return new EntryService.EntryDraft(
            Title: title.Trim(),
            Subtitle: Str("subtitle")?.Trim(),
            Description: Str("description"),
            Tags: Str("tags")?.Trim(),
            Url: Str("url")?.Trim(),
            ExtraJson: extra);
    }

    private static string StripFences(string text)
    {
        var t = text.Trim();
        if (t.StartsWith("```"))
        {
            var firstNewline = t.IndexOf('\n');
            if (firstNewline > 0) t = t[(firstNewline + 1)..];
            var fenceEnd = t.LastIndexOf("```", StringComparison.Ordinal);
            if (fenceEnd >= 0) t = t[..fenceEnd];
        }
        return t.Trim();
    }
}

/// <summary>Structured Portfolio Studio input (mirrors the edit form).</summary>
public sealed record StudioBrief(
    string? FullName = null,
    string? CurrentRole = null,
    string? YearsOfExperience = null,
    string? CompanyOrSchool = null,
    string? Location = null,
    string? KeySkills = null,
    string? ProjectsBuilt = null,
    string? Achievements = null,
    string? Education = null,
    string? Interests = null,
    string? Now = null,
    string? Tone = null,
    string? Audience = null,
    string? Notes = null);

/// <summary>Full publish payload: optional headline/bio + section entries.</summary>
public sealed record StudioPublish(
    string? Headline,
    string? Bio,
    IReadOnlyDictionary<string, List<EntryService.EntryDraft>> Sections);

/// <summary>Result of a Studio generation call.</summary>
public sealed record StudioGenerateResult(
    bool Success,
    string? ErrorCode,
    string? ErrorMessage,
    IReadOnlyList<EntryService.EntryDraft>? Entries,
    IReadOnlyDictionary<string, List<EntryService.EntryDraft>>? Sections)
{
    public static StudioGenerateResult Ok(IReadOnlyList<EntryService.EntryDraft> entries)
        => new(true, null, null, entries, null);

    public static StudioGenerateResult Ok(IReadOnlyDictionary<string, List<EntryService.EntryDraft>> sections)
        => new(true, null, null, null, sections);

    public static StudioGenerateResult Fail(string code, string message)
        => new(false, code, message, null, null);
}
