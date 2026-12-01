// File: ProjectService.Infrastructure/Services/ProjectJsonValidator.cs
// layer:    Infrastructure / Services
// purpose:  Validates the jsonb payloads (Content, Seo, Links, Demo) on write.
//           Mirrors the plan's "Zod-equivalent" validation — rejects malformed
//           JSON and enforces structural constraints per field.

using System.Text.Json;

namespace ProjectService.Infrastructure.Services;

/// <summary>Validates project jsonb fields. Returns null on success, error code on failure.</summary>
public static class ProjectJsonValidator
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    /// <summary>Validate all jsonb fields. Returns first error or null.</summary>
    public static string? ValidateAll(string? content, string? seo, string? links, string? demo)
    {
        if (content is not null && ValidateContent(content) is { } ce) return ce;
        if (seo is not null && ValidateSeo(seo) is { } se) return se;
        if (links is not null && ValidateLinks(links) is { } le) return le;
        if (demo is not null && ValidateDemo(demo) is { } de) return de;
        return null;
    }

    /// <summary>Validate the Content jsonb (rich detail payload).</summary>
    public static string? ValidateContent(string json)
    {
        if (!TryParse(json, out var doc, out var err)) return err;
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return "content_must_be_object";

            // Optional arrays with max sizes
            if (root.TryGetProperty("badges", out var badges) && badges.ValueKind == JsonValueKind.Array)
            {
                if (badges.GetArrayLength() > 20) return "content_badges_too_many";
            }
            if (root.TryGetProperty("capabilities", out var caps) && caps.ValueKind == JsonValueKind.Array)
            {
                if (caps.GetArrayLength() > 50) return "content_capabilities_too_many";
            }
            if (root.TryGetProperty("howItWorks", out var hiw) && hiw.ValueKind == JsonValueKind.Array)
            {
                if (hiw.GetArrayLength() > 20) return "content_how_it_works_too_many";
            }
            if (root.TryGetProperty("techStack", out var ts) && ts.ValueKind == JsonValueKind.Array)
            {
                if (ts.GetArrayLength() > 50) return "content_tech_stack_too_many";
            }
            if (root.TryGetProperty("screenshots", out var ss) && ss.ValueKind == JsonValueKind.Array)
            {
                if (ss.GetArrayLength() > 20) return "content_screenshots_too_many";
                foreach (var item in ss.EnumerateArray())
                {
                    if (item.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String)
                    {
                        var u = url.GetString();
                        if (u is not null && !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                            && !u.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                            return "content_screenshot_url_must_be_http";
                    }
                }
            }
            if (root.TryGetProperty("useCases", out var uc) && uc.ValueKind == JsonValueKind.Array)
            {
                if (uc.GetArrayLength() > 20) return "content_use_cases_too_many";
            }
        }
        return null;
    }

    /// <summary>Validate the Seo jsonb.</summary>
    public static string? ValidateSeo(string json)
    {
        if (!TryParse(json, out var doc, out var err)) return err;
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return "seo_must_be_object";

            if (root.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
            {
                if (title.GetString() is { Length: > 200 }) return "seo_title_too_long";
            }
            if (root.TryGetProperty("description", out var desc) && desc.ValueKind == JsonValueKind.String)
            {
                if (desc.GetString() is { Length: > 500 }) return "seo_description_too_long";
            }
            if (root.TryGetProperty("ogImage", out var og) && og.ValueKind == JsonValueKind.String)
            {
                var u = og.GetString();
                if (u is not null && !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    return "seo_og_image_must_be_https";
            }
            if (root.TryGetProperty("canonicalUrl", out var cu) && cu.ValueKind == JsonValueKind.String)
            {
                var u = cu.GetString();
                if (u is not null && !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    return "seo_canonical_url_must_be_https";
            }
        }
        return null;
    }

    /// <summary>Validate the Links jsonb.</summary>
    public static string? ValidateLinks(string json)
    {
        if (!TryParse(json, out var doc, out var err)) return err;
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return "links_must_be_object";

            string[] urlFields = ["repoUrl", "liveUrl", "demoUrl"];
            foreach (var field in urlFields)
            {
                if (root.TryGetProperty(field, out var v) && v.ValueKind == JsonValueKind.String)
                {
                    var u = v.GetString();
                    if (u is not null && !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                        return $"links_{field}_must_be_https";
                }
            }
        }
        return null;
    }

    /// <summary>Validate the Demo jsonb (typed demo config).</summary>
    public static string? ValidateDemo(string json)
    {
        if (!TryParse(json, out var doc, out var err)) return err;
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return "demo_must_be_object";

            // type is required
            if (!root.TryGetProperty("type", out var typeProp) || typeProp.ValueKind != JsonValueKind.String)
                return "demo_type_required";
            var type = typeProp.GetString();
            string[] validTypes = ["none", "embed", "iframe", "proxy_chat"];
            if (type is null || !validTypes.Contains(type, StringComparer.OrdinalIgnoreCase))
                return "demo_type_invalid";

            // url must be https if present
            if (root.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String)
            {
                var u = url.GetString();
                if (u is not null && !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    return "demo_url_must_be_https";
            }

            // chat config validation
            if (root.TryGetProperty("chat", out var chat) && chat.ValueKind == JsonValueKind.Object)
            {
                if (chat.TryGetProperty("maxTurns", out var mt) && mt.ValueKind == JsonValueKind.Number)
                {
                    if (mt.GetInt32() is < 1 or > 100) return "demo_chat_max_turns_out_of_range";
                }
                if (chat.TryGetProperty("rateLimitPerSession", out var rl) && rl.ValueKind == JsonValueKind.Number)
                {
                    if (rl.GetInt32() is < 1 or > 1000) return "demo_chat_rate_limit_out_of_range";
                }
                if (chat.TryGetProperty("endpoint", out var ep) && ep.ValueKind == JsonValueKind.String)
                {
                    var e = ep.GetString();
                    if (e is not null && !e.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                        return "demo_chat_endpoint_must_be_https";
                }
                if (chat.TryGetProperty("systemPrompt", out var sp) && sp.ValueKind == JsonValueKind.String)
                {
                    if (sp.GetString() is { Length: > 10000 }) return "demo_chat_system_prompt_too_long";
                }
            }

            // fallbackMessage length
            if (root.TryGetProperty("fallbackMessage", out var fm) && fm.ValueKind == JsonValueKind.String)
            {
                if (fm.GetString() is { Length: > 2000 }) return "demo_fallback_message_too_long";
            }
        }
        return null;
    }

    private static bool TryParse(string json, out JsonDocument doc, out string? error)
    {
        error = null;
        try
        {
            doc = JsonDocument.Parse(json);
            return true;
        }
        catch (JsonException)
        {
            doc = null!;
            error = "invalid_json";
            return false;
        }
    }
}
