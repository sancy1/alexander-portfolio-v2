// filepath: LandingPageService.Domain/Entities/SiteConfig.cs
// layer:    Domain / Entities
// purpose:  Represents site-wide configuration settings for the landing page

namespace LandingPageService.Domain.Entities;

/// <summary>
/// Site-wide configuration settings for the landing page. Stores theme, SEO,
/// social links, and other global settings as JSON.
/// </summary>
public sealed class SiteConfig
{
    /// <summary>Primary key.</summary>
    public Guid Id { get; set; }

    /// <summary>Configuration key (e.g., "theme", "seo", "social", "analytics").</summary>
    public string ConfigKey { get; set; } = string.Empty;

    /// <summary>JSON configuration value.</summary>
    public string ConfigValue { get; set; } = string.Empty;

    /// <summary>Description of this configuration.</summary>
    public string? Description { get; set; }

    /// <summary>Whether this config is active.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Version for optimistic concurrency.</summary>
    public int Version { get; set; } = 1;

    /// <summary>When the config was created.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>When the config was last updated.</summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>User ID who last updated this config.</summary>
    public Guid? UpdatedBy { get; set; }
}
