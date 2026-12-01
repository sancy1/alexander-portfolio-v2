// File: ProjectService.Application/Interfaces/IContentSanitizer.cs
// Purpose: HTML sanitization + plain-text extraction contract (S08).
// Layer: Application

namespace ProjectService.Application.Interfaces;

/// <summary>Sanitizes user-supplied HTML and derives searchable plain text.</summary>
public interface IContentSanitizer
{
    /// <summary>Returns HTML safe to persist/serve (scripts, event handlers, javascript: URLs removed).</summary>
    string SanitizeHtml(string? html);

    /// <summary>Extracts plain text from HTML for search index and previews.</summary>
    string ExtractText(string? html);
}
