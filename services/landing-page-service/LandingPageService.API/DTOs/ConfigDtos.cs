// filepath: LandingPageService.API/DTOs/ConfigDtos.cs
// layer:    API / DTOs
// purpose:  Data transfer objects for site configuration

namespace LandingPageService.API.DTOs;

/// <summary>
/// DTO for site configuration responses.
/// </summary>
public sealed class SiteConfigDto
{
    /// <summary>Config ID.</summary>
    public Guid Id { get; set; }

    /// <summary>Configuration key.</summary>
    public string ConfigKey { get; set; } = string.Empty;

    /// <summary>JSON configuration value.</summary>
    public object ConfigValue { get; set; } = new();

    /// <summary>Description.</summary>
    public string? Description { get; set; }

    /// <summary>Whether this config is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>When the config was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When the config was last updated.</summary>
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// DTO for creating/updating site configuration.
/// </summary>
public sealed class UpsertSiteConfigRequest
{
    /// <summary>Configuration key.</summary>
    public string ConfigKey { get; set; } = string.Empty;

    /// <summary>JSON configuration value.</summary>
    public object ConfigValue { get; set; } = new();

    /// <summary>Description.</summary>
    public string? Description { get; set; }

    /// <summary>Whether this config is active.</summary>
    public bool IsActive { get; set; } = true;
}

/// <summary>
/// DTO for theme configuration.
/// </summary>
public sealed class ThemeConfigDto
{
    /// <summary>Primary color.</summary>
    public string PrimaryColor { get; set; } = "#3B82F6";

    /// <summary>Secondary color.</summary>
    public string SecondaryColor { get; set; } = "#10B981";

    /// <summary>Background color.</summary>
    public string BackgroundColor { get; set; } = "#FFFFFF";

    /// <summary>Text color.</summary>
    public string TextColor { get; set; } = "#1F2937";

    /// <summary>Font family.</summary>
    public string FontFamily { get; set; } = "Inter";

    /// <summary>Dark mode enabled.</summary>
    public bool DarkMode { get; set; } = false;
}

/// <summary>
/// DTO for SEO configuration.
/// </summary>
public sealed class SeoConfigDto
{
    /// <summary>Site title.</summary>
    public string SiteTitle { get; set; } = string.Empty;

    /// <summary>Site description.</summary>
    public string SiteDescription { get; set; } = string.Empty;

    /// <summary>Site keywords.</summary>
    public List<string> Keywords { get; set; } = new();

    /// <summary>OG image URL.</summary>
    public string? OgImageUrl { get; set; }

    /// <summary>Twitter handle.</summary>
    public string? TwitterHandle { get; set; }
}

/// <summary>
/// DTO for social links configuration.
/// </summary>
public sealed class SocialConfigDto
{
    /// <summary>GitHub URL.</summary>
    public string? GitHub { get; set; }

    /// <summary>LinkedIn URL.</summary>
    public string? LinkedIn { get; set; }

    /// <summary>Twitter URL.</summary>
    public string? Twitter { get; set; }

    /// <summary>Instagram URL.</summary>
    public string? Instagram { get; set; }

    /// <summary>Email address.</summary>
    public string? Email { get; set; }
}
