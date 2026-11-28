// File: BlogService.API/DTOs/PostDtos.cs
// Purpose: Request/response DTOs for the posts API (S07).

using System.ComponentModel.DataAnnotations;

namespace BlogService.API.DTOs;

public sealed record CreatePostRequest(
    [Required, StringLength(300, MinimumLength = 1)] string Title,
    [StringLength(2000)] string? Excerpt,
    string? BodyHtml,
    string? BodyMarkdown,
    Guid? CategoryId);

public sealed record UpdatePostRequest(
    [StringLength(300, MinimumLength = 1)] string? Title,
    [StringLength(2000)] string? Excerpt,
    string? BodyHtml,
    string? BodyMarkdown,
    Guid? CategoryId,
    [StringLength(200)] string? MetaTitle,
    [StringLength(500)] string? MetaDescription,
    [StringLength(100)] string? FocusKeyword);

public sealed record TransitionPostRequest(
    [Required] string Status,
    DateTime? ScheduledAt);

public sealed record PostResponse(
    Guid Id,
    Guid AuthorId,
    string Title,
    string Slug,
    string? Excerpt,
    string Status,
    string Origin,
    Guid? CategoryId,
    string? CategoryName,
    int WordCount,
    int ReadMinutes,
    bool Featured,
    DateTime? PublishedAt,
    DateTime? ScheduledAt,
    DateTime CreatedAt,
    DateTime? UpdatedAt);
