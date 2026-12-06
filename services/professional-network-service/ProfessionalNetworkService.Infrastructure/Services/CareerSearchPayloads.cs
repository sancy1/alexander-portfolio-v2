// File: ProfessionalNetworkService.Infrastructure/Services/CareerSearchPayloads.cs
// layer:    Infrastructure / Services
// purpose:  Maps CareerMatrix entities to the payload contract consumed by
//           search-service SkillIndexingAdapter.

using System.Text.Json;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;

namespace ProfessionalNetworkService.Infrastructure.Services;

public static class CareerSearchPayloads
{
    public static object ToSkillPayload(Skill s) => new
    {
        entityType = "skill",
        id = s.Id,
        title = s.Name,
        description = s.Mark,
        content = string.Empty,
        slug = Slugify(s.Name),
        category = "skills",
        tags = new[] { s.Mark },
        publishedAt = s.CreatedAt,
        updatedAt = s.UpdatedAt,
        visibility = s.IsActive ? "public" : "private",
        popularityScore = 0m
    };

    public static object ToExperiencePayload(Experience e) => new
    {
        entityType = "experience",
        id = e.Id,
        title = $"{e.Role} at {e.Company}",
        description = e.Description,
        content = e.Bullets,
        slug = Slugify($"{e.Role}-{e.Company}"),
        category = "experience",
        tags = ParseTags(e.Tags),
        publishedAt = e.PeriodStart,
        updatedAt = e.UpdatedAt,
        visibility = e.IsActive ? "public" : "private",
        popularityScore = 0m
    };

    public static object ToCertificationPayload(Certification c) => new
    {
        entityType = "certification",
        id = c.Id,
        title = c.Title,
        description = $"{c.Issuer} ({c.Type})",
        content = string.Empty,
        slug = Slugify(c.Title),
        category = "certifications",
        tags = new[] { c.Type },
        publishedAt = c.IssuedDate,
        updatedAt = c.UpdatedAt,
        visibility = c.IsActive ? "public" : "private",
        popularityScore = 0m
    };

    private static string[] ParseTags(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return Array.Empty<string>();
            return doc.RootElement.EnumerateArray()
                .Select(t => t.GetString() ?? string.Empty)
                .Where(t => t.Length > 0)
                .ToArray();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static string Slugify(string value)
    {
        var chars = value.Trim().ToLowerInvariant()
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')
            .ToArray();
        var slug = new string(chars);
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Trim('-');
    }
}
