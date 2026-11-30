// File: RecordService.Infrastructure/Services/ImageKitService.cs
// layer:    Infrastructure / Services
// purpose:  ImageKit REST upload/delete for record media (folder "record").
//           Auth: HTTP Basic with private key as username (ImageKit convention).

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace RecordService.Infrastructure.Services;

public sealed record ImageKitUploadResult(bool Success, string? FileId, string? Url, string? ThumbnailUrl, string? Error);

public sealed class ImageKitService
{
    private readonly HttpClient _http;
    private readonly string _privateKey;
    private readonly string _folder;
    private readonly ILogger<ImageKitService> _logger;

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/gif", "image/webp",
        "application/pdf", "text/markdown", "text/plain",
    };

    public const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    public ImageKitService(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<ImageKitService> logger)
    {
        _http = httpClientFactory.CreateClient("imagekit-api");
        _privateKey = Environment.GetEnvironmentVariable("IMAGEKIT_PRIVATE_KEY")
            ?? configuration["ImageKit:PrivateKey"]
            ?? throw new InvalidOperationException("IMAGEKIT_PRIVATE_KEY is not set. Check .env");
        _folder = Environment.GetEnvironmentVariable("IMAGEKIT_FOLDER") ?? "record";
        _logger = logger;
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(_privateKey + ":")));
    }

    public static bool IsAllowedContentType(string? contentType) =>
        contentType is not null && AllowedContentTypes.Contains(contentType);

    /// <summary>Sanitize a filename for ImageKit (alnum, dot, dash, underscore only).</summary>
    public static string SanitizeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName);
        var clean = string.Concat(name.Where(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_'));
        return string.IsNullOrWhiteSpace(clean) ? $"upload-{Guid.NewGuid():N}" : clean;
    }

    /// <summary>Upload a file stream to ImageKit. Returns fileId + URLs on success.</summary>
    public async Task<ImageKitUploadResult> UploadAsync(
        Stream content, string fileName, string contentType, long length,
        string? altText, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent();
        var fileContent = new StreamContent(content);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);
        form.Add(new StringContent(_folder), "folder");
        form.Add(new StringContent("true"), "useUniqueFileName");
        if (!string.IsNullOrWhiteSpace(altText))
        {
            form.Add(new StringContent(altText), "tags");
        }

        try
        {
            var response = await _http.PostAsync("https://upload.imagekit.io/api/v1/files/upload", form, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("ImageKit upload failed: {Status} {Body}", (int)response.StatusCode, body);
                return new ImageKitUploadResult(false, null, null, null, $"imagekit_{(int)response.StatusCode}");
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var fileId = root.TryGetProperty("fileId", out var fid) ? fid.GetString() : null;
            var url = root.TryGetProperty("url", out var u) ? u.GetString() : null;
            var thumbnail = root.TryGetProperty("thumbnailUrl", out var t) ? t.GetString() : null;
            if (fileId is null || url is null)
            {
                return new ImageKitUploadResult(false, null, null, null, "imagekit_bad_response");
            }
            return new ImageKitUploadResult(true, fileId, url, thumbnail, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ImageKit upload threw");
            return new ImageKitUploadResult(false, null, null, null, "imagekit_unreachable");
        }
    }

    /// <summary>Delete a file from ImageKit by fileId. Best-effort.</summary>
    public async Task<bool> DeleteAsync(string fileId, CancellationToken ct = default)
    {
        try
        {
            var response = await _http.DeleteAsync(
                $"https://api.imagekit.io/v1/files/{Uri.EscapeDataString(fileId)}", ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ImageKit delete failed for {FileId}", fileId);
            return false;
        }
    }
}
