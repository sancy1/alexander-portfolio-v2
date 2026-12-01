// File: ProjectService.Domain/Entities/Project.cs
// layer:    Domain / Entities
// purpose:  Admin-curated showcase project — one row per project in the public
//           portfolio grid and detail/demo page. Public reads serve only
//           status = published; all writes are admin-only.

namespace ProjectService.Domain.Entities;

/// <summary>Lifecycle status of a project.</summary>
public enum ProjectStatus
{
    /// <summary>Work in progress; never served publicly.</summary>
    Draft = 0,

    /// <summary>Live on the public site.</summary>
    Published = 1,

    /// <summary>Removed from public view; retained for audit/history.</summary>
    Archived = 2,
}

/// <summary>Grouping tab on the listing page.</summary>
public enum ProjectTab
{
    /// <summary>Highlighted projects.</summary>
    Featured = 0,

    /// <summary>Personal projects.</summary>
    Personal = 1,

    /// <summary>Experimental / playground projects.</summary>
    Experimental = 2,
}

/// <summary>
/// A showcase project. Card fields mirror the frontend Project type; the rich
/// per-project detail content (live demo config, capabilities, how-it-works,
/// tech stack, screenshots, architecture, use cases) lives in <see cref="Content"/>
/// as jsonb.
/// </summary>
public sealed class Project
{
    public Guid Id { get; set; }

    /// <summary>URL slug — unique, immutable after publish (e.g. "ai-weather-rag").</summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Short description for the card (max 500 chars).</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Comma-separated tech tags rendered as chips (max 500 chars).</summary>
    public string? Tags { get; set; }

    /// <summary>Category id (logical ref to project_categories.id, no FK across schemas).</summary>
    public Guid CategoryId { get; set; }

    /// <summary>Grouping tab: Featured | Personal | Experimental.</summary>
    public ProjectTab Tab { get; set; }

    /// <summary>Calendar year shown on the card (2022–2099).</summary>
    public int Year { get; set; }

    /// <summary>Shows the "Featured" badge on the card.</summary>
    public bool IsFeatured { get; set; }

    /// <summary>Icon key mapped to a Lucide icon by the frontend (e.g. "bot", "cpu", "globe").</summary>
    public string IconKey { get; set; } = string.Empty;

    /// <summary>Gradient start color (hex, e.g. "#6366f1").</summary>
    public string HueFrom { get; set; } = string.Empty;

    /// <summary>Gradient end color (hex, e.g. "#d946ef").</summary>
    public string HueTo { get; set; } = string.Empty;

    /// <summary>Canonical ordering for prev/next navigation and default listing order.</summary>
    public int SortOrder { get; set; }

    /// <summary>Lifecycle status.</summary>
    public ProjectStatus Status { get; set; } = ProjectStatus.Draft;

    /// <summary>When the project was first published. Null until first publish.</summary>
    public DateTime? PublishedAt { get; set; }

    /// <summary>
    /// Rich per-project detail payload as jsonb:
    /// { liveDemo: { type, url, config }, badges[], capabilities[{icon,label}],
    ///   tryIt: { enabled, placeholder, endpoint }, howItWorks[{step,title,description}],
    ///   techStack[{name,icon}], screenshots[{url,caption}], architecture{...},
    ///   useCases[{title,description}] }
    /// </summary>
    public string? Content { get; set; }

    /// <summary>SEO overrides: { title?, description?, ogImage?, canonicalUrl?, keywords? }.</summary>
    public string? Seo { get; set; }

    /// <summary>External links: { repoUrl?, liveUrl?, demoUrl? }.</summary>
    public string? Links { get; set; }

    /// <summary>
    /// Typed demo configuration as jsonb:
    /// { type: "none"|"embed"|"iframe"|"proxy_chat", title?, description?, url?,
    ///   chat?: { placeholder, systemPrompt, maxTurns, rateLimitPerSession, endpoint, allowedOrigins? },
    ///   fallbackMessage? }
    /// </summary>
    public string? Demo { get; set; }

    /// <summary>Optimistic-concurrency counter; incremented on every update.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Admin user id who created the project (logical ref, no FK).</summary>
    public Guid CreatedBy { get; set; }

    /// <summary>Admin user id who last updated the project.</summary>
    public Guid? UpdatedBy { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
