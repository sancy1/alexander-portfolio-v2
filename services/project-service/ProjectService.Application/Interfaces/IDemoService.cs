// File: ProjectService.Application/Interfaces/IDemoService.cs
// Purpose: Interactive demo engine — session lifecycle + proxied demo queries
//          with SSRF guard, rate limiting, and resilience.
// Layer: Application

namespace ProjectService.Application.Interfaces;

/// <summary>Demo session creation result.</summary>
public sealed record DemoSessionResult(
    bool Success,
    string? Error,
    Guid? SessionId = null,
    string? DemoType = null,
    string? TargetUrl = null);

/// <summary>Demo query result — matches plan §3: { reply, citations?, fallback? }.</summary>
public sealed record DemoQueryResult(
    bool Success,
    string? Error,
    string? Reply = null,
    IReadOnlyList<string>? Citations = null,
    bool Fallback = false,
    int StatusCode = 0);

/// <summary>Demo engine service.</summary>
public interface IDemoService
{
    /// <summary>Create a demo session for a published project. Validates demo config + SSRF + captcha.</summary>
    Task<DemoSessionResult> CreateSessionAsync(
        string slug, string visitorId, string? captchaToken, string? ip, string? userAgent, CancellationToken ct = default);

    /// <summary>Execute a demo query through the project's configured endpoint. Requires visitorId for session ownership verification.</summary>
    Task<DemoQueryResult> ExecuteQueryAsync(
        string slug, Guid sessionId, string visitorId, string query, CancellationToken ct = default);

    /// <summary>Close a demo session.</summary>
    Task<bool> CloseSessionAsync(Guid sessionId, string visitorId, CancellationToken ct = default);
}
