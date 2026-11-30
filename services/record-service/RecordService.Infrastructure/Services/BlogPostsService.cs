// File: RecordService.Infrastructure/Services/BlogPostsService.cs
// layer:    Infrastructure / Services
// purpose:  Fetches the member's published blog posts from blog-service for the
//           public record "Blog" tab. Anonymous call — blog-service exposes
//           GET /api/v1/blog/posts/authors/{username} publicly.

using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace RecordService.Infrastructure.Services;

public sealed class BlogPostsService
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<BlogPostsService> _logger;

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public BlogPostsService(IHttpClientFactory httpFactory, ILogger<BlogPostsService> logger)
    {
        _httpFactory = httpFactory;
        _logger = logger;
    }

    /// <summary>
    /// Returns published posts for the given username, or an empty list when the
    /// member has no blog presence / blog-service is unreachable (non-fatal).
    /// </summary>
    public async Task<IReadOnlyList<BlogPostItem>> ListPublishedAsync(
        string username, int page, int pageSize, CancellationToken ct = default)
    {
        try
        {
            var client = _httpFactory.CreateClient("blog-service");
            var url = $"api/v1/blog/posts/authors/{Uri.EscapeDataString(username)}?page={page}&pageSize={pageSize}";
            using var resp = await client.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
            {
                if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
                    return Array.Empty<BlogPostItem>();
                _logger.LogWarning("blog-service author lookup failed: {Status}", (int)resp.StatusCode);
                return Array.Empty<BlogPostItem>();
            }

            var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return Array.Empty<BlogPostItem>();

            var result = new List<BlogPostItem>();
            foreach (var it in items.EnumerateArray())
            {
                result.Add(new BlogPostItem(
                    GetString(it, "id"),
                    GetString(it, "title"),
                    GetString(it, "slug"),
                    GetString(it, "excerpt"),
                    GetString(it, "category"),
                    GetString(it, "publishedAt")));
            }
            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "blog-service author posts fetch failed for {Username}", username);
            return Array.Empty<BlogPostItem>();
        }
    }

    private static string? GetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}

public sealed record BlogPostItem(
    string? Id, string? Title, string? Slug, string? Excerpt,
    string? Category, string? PublishedAt);
