// File: BlogService.API/Security/ApiKeyContext.cs
// layer:    API / Security
// purpose:  Scoped accessor for the authenticated API key + scope checks (S28).

using BlogService.Domain.Entities;
using Microsoft.AspNetCore.Http;

namespace BlogService.API.Security;

/// <summary>Snapshot of the API-key-authenticated caller for /api/v1/external/*.</summary>
public interface IApiKeyContext
{
    /// <summary>The authenticated key, or null when the request isn't API-key auth.</summary>
    ApiKey? Current { get; }

    /// <summary>True when the current key grants the given scope.</summary>
    bool HasScope(string scope);
}

public sealed class ApiKeyContextAccessor : IApiKeyContext
{
    private readonly IHttpContextAccessor _http;

    public ApiKeyContextAccessor(IHttpContextAccessor http) => _http = http;

    public ApiKey? Current => _http.HttpContext?.Items["ApiKey"] as ApiKey;

    public bool HasScope(string scope)
        => Current?.Scopes.Any(s => s.Scope == scope) == true;
}
