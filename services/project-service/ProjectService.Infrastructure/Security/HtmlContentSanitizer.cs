// File: ProjectService.Infrastructure/Security/HtmlContentSanitizer.cs
// Purpose: HtmlSanitizer-backed IContentSanitizer (S08).
//          Allowlist approach: only structural/formatting tags survive;
//          scripts, event handlers, javascript: URLs and style attributes are stripped.
// Layer: Infrastructure

using ProjectService.Application.Interfaces;
using Ganss.Xss;

namespace ProjectService.Infrastructure.Security;

/// <summary>
/// Singleton sanitizer. HtmlSanitizer is thread-safe after configuration.
/// Allowed tags cover article formatting; everything else is removed
/// (contents of disallowed tags are kept as text where KeepChildNodes applies).
/// </summary>
public sealed class HtmlContentSanitizer : IContentSanitizer
{
    private readonly HtmlSanitizer _sanitizer;

    public HtmlContentSanitizer()
    {
        _sanitizer = new HtmlSanitizer();

        _sanitizer.AllowedTags.Clear();
        foreach (var tag in new[]
        {
            "p", "br", "hr", "div", "span",
            "h1", "h2", "h3", "h4", "h5", "h6",
            "strong", "b", "em", "i", "u", "s", "del", "ins", "mark", "small", "sub", "sup",
            "ul", "ol", "li", "blockquote", "pre", "code",
            "a", "img", "figure", "figcaption",
            "table", "thead", "tbody", "tfoot", "tr", "th", "td",
            "caption"
        })
        {
            _sanitizer.AllowedTags.Add(tag);
        }

        _sanitizer.AllowedAttributes.Clear();
        foreach (var attr in new[] { "href", "title", "alt", "src", "width", "height", "class", "id", "colspan", "rowspan" })
        {
            _sanitizer.AllowedAttributes.Add(attr);
        }

        // URI schemes: http/https/mailto only — javascript:, data:, vbscript: rejected.
        _sanitizer.AllowedSchemes.Clear();
        _sanitizer.AllowedSchemes.Add("http");
        _sanitizer.AllowedSchemes.Add("https");
        _sanitizer.AllowedSchemes.Add("mailto");

        _sanitizer.AllowedAtRules.Clear();
        _sanitizer.AllowedCssProperties.Clear();
        _sanitizer.KeepChildNodes = true;
    }

    public string SanitizeHtml(string? html)
        => string.IsNullOrEmpty(html) ? string.Empty : _sanitizer.Sanitize(html);

    public string ExtractText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;
        var sanitized = SanitizeHtml(html);
        // Strip tags, decode entities, collapse whitespace.
        var text = System.Text.RegularExpressions.Regex.Replace(sanitized, "<[^>]+>", " ");
        text = System.Net.WebUtility.HtmlDecode(text);
        return System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
    }
}
