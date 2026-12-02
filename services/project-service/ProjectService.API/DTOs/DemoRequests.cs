// File: ProjectService.API/DTOs/DemoRequests.cs
// Purpose: Request bodies for the interactive demo endpoints.

namespace ProjectService.API.DTOs;

public sealed class DemoSessionRequest
{
    /// <summary>Client-generated anonymous visitor id (UUID recommended).</summary>
    public string VisitorId { get; set; } = string.Empty;

    /// <summary>Captcha token (Cloudflare Turnstile / hCaptcha) — required if DEMO_CAPTCHA_SECRET is set.</summary>
    public string? CaptchaToken { get; set; }
}

public sealed class DemoQueryRequest
{
    public Guid SessionId { get; set; }
    public string VisitorId { get; set; } = string.Empty;
    public string Query { get; set; } = string.Empty;
}

public sealed class DemoCloseRequest
{
    public Guid SessionId { get; set; }
    public string VisitorId { get; set; } = string.Empty;
}
