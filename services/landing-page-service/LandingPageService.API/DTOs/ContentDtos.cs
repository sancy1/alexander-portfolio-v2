// filepath: LandingPageService.API/DTOs/ContentDtos.cs
// layer:    API / DTOs
// purpose:  Data transfer objects for content management

namespace LandingPageService.API.DTOs;

/// <summary>
/// DTO for content section responses.
/// </summary>
public sealed class ContentSectionDto
{
    /// <summary>Section ID.</summary>
    public Guid Id { get; set; }

    /// <summary>Section type (intro, identity, story, etc.).</summary>
    public string SectionType { get; set; } = string.Empty;

    /// <summary>JSON content specific to this section.</summary>
    public object Content { get; set; } = new();

    /// <summary>Whether this section is published.</summary>
    public bool IsPublished { get; set; }

    /// <summary>Display order.</summary>
    public int DisplayOrder { get; set; }

    /// <summary>Version for optimistic concurrency.</summary>
    public int Version { get; set; }

    /// <summary>When the section was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When the section was last updated.</summary>
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// DTO for creating/updating content sections.
/// </summary>
public sealed class UpsertContentSectionRequest
{
    /// <summary>Section type (intro, identity, story, etc.).</summary>
    public string SectionType { get; set; } = string.Empty;

    /// <summary>JSON content specific to this section.</summary>
    public object Content { get; set; } = new();

    /// <summary>Whether this section is published.</summary>
    public bool IsPublished { get; set; } = true;

    /// <summary>Display order.</summary>
    public int DisplayOrder { get; set; } = 0;
}

/// <summary>
/// DTO for intro content specifically.
/// </summary>
public sealed class IntroContentDto
{
    /// <summary>Headline text.</summary>
    public string Headline { get; set; } = string.Empty;

    /// <summary>Subheadline text.</summary>
    public string Subheadline { get; set; } = string.Empty;

    /// <summary>Description text.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Call-to-action button text.</summary>
    public string CtaText { get; set; } = string.Empty;

    /// <summary>Call-to-action URL.</summary>
    public string CtaUrl { get; set; } = string.Empty;
}

/// <summary>
/// DTO for identity content specifically.
/// </summary>
public sealed class IdentityContentDto
{
    /// <summary>Full name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Professional title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Bio/description.</summary>
    public string Bio { get; set; } = string.Empty;

    /// <summary>Location.</summary>
    public string Location { get; set; } = string.Empty;

    /// <summary>Email address.</summary>
    public string Email { get; set; } = string.Empty;
}

/// <summary>
/// DTO for story content specifically.
/// </summary>
public sealed class StoryContentDto
{
    /// <summary>Story title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Story content (markdown or HTML).</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>Story image URL.</summary>
    public string? ImageUrl { get; set; }
}

/// <summary>
/// DTO for values content specifically.
/// </summary>
public sealed class ValuesContentDto
{
    /// <summary>Section title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>List of values.</summary>
    public List<ValueItemDto> Values { get; set; } = new();
}

/// <summary>
/// DTO for a single value item.
/// </summary>
public sealed class ValueItemDto
{
    /// <summary>Value name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Value description.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Icon identifier.</summary>
    public string? Icon { get; set; }
}

/// <summary>
/// DTO for interest content specifically.
/// </summary>
public sealed class InterestContentDto
{
    /// <summary>Section title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>List of interests.</summary>
    public List<string> Interests { get; set; } = new();
}

/// <summary>
/// DTO for passion content specifically.
/// </summary>
public sealed class PassionContentDto
{
    /// <summary>Section title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>List of passions.</summary>
    public List<PassionItemDto> Passions { get; set; } = new();
}

/// <summary>
/// DTO for a single passion item.
/// </summary>
public sealed class PassionItemDto
{
    /// <summary>Passion name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Passion description.</summary>
    public string Description { get; set; } = string.Empty;
}

/// <summary>
/// DTO for hobbies content specifically.
/// </summary>
public sealed class HobbiesContentDto
{
    /// <summary>Section title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>List of hobbies.</summary>
    public List<string> Hobbies { get; set; } = new();
}

/// <summary>
/// DTO for beyond-code content specifically.
/// </summary>
public sealed class BeyondCodeContentDto
{
    /// <summary>Section title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Content text.</summary>
    public string Content { get; set; } = string.Empty;
}

/// <summary>
/// DTO for quote content specifically.
/// </summary>
public sealed class QuoteContentDto
{
    /// <summary>The quote text.</summary>
    public string Quote { get; set; } = string.Empty;

    /// <summary>The quote author.</summary>
    public string Author { get; set; } = string.Empty;
}
