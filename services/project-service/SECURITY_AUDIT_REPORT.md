# Project-Service Security Audit Report

**Service:** `project-service` (.NET 10 / ASP.NET Core, port 5296)
**Audit Date:** 2026-12-01
**Scope:** Full source-code review — API controllers, services, middleware, security handlers, EF configurations, Program.cs startup, Dockerfile, .env.example, design docs (`plan.md`, `projects.md`), OWASP ASVS Level 2 checklist.
**Method:** Static analysis only. No live testing. No secrets exposed.

---

## Executive Summary

The project-service has a **solid security baseline**: admin-only writes with JWT role enforcement, transactional outbox with per-consumer API-key auth, SSRF guards on demo proxy, JSONB schema validation, magic-byte upload sniffing, rate limiting, security headers, and optimistic concurrency. However, **two high-severity findings** and several medium/low issues were identified.

| Severity | Count |
|---|---|
| Critical | 0 |
| High | 2 |
| Medium | 4 |
| Low | 5 |
| Informational | 3 |

---

## Findings

### HIGH-01: Redis SSL Certificate Validation Disabled

**File:** `ProjectService.API/Program.cs:388-391` and `ProjectService.Infrastructure/Caching/RedisConnectionManager.cs:51-56`

**Evidence:**
```csharp
// Program.cs
configOptions.CertificateValidation += (_, _, _, errors) =>
{
    return errors == System.Net.Security.SslPolicyErrors.None;
};

// RedisConnectionManager.cs
cfg.CertificateValidation += (_, _, _, errors) =>
{
    if (errors == System.Net.Security.SslPolicyErrors.None) return true;
    _logger.LogWarning("Redis SSL warning: {Errors}", errors);
    return true;  // <-- ACCEPTS ALL CERTIFICATE ERRORS
};
```

**Impact:** The `RedisConnectionManager` accepts **all** SSL certificate errors, including hostname mismatch, untrusted CA, and expired certificates. An attacker performing a man-in-the-middle attack on the Redis connection could intercept cached data, rate-limit state, and token blacklist entries. The `Program.cs` version is stricter (only accepts `SslPolicyErrors.None`) but the `RedisConnectionManager` version overrides it with a permissive callback.

**Remediation:** Remove the permissive `CertificateValidation` callback in `RedisConnectionManager.cs`. If self-signed certificates are required for development, gate the bypass behind an explicit `REDIS_ALLOW_INSECURE_SSL=true` environment variable that is never set in production.

---

### HIGH-02: Demo Query Endpoint Missing Session Ownership Check

**File:** `ProjectService.Infrastructure/Services/DemoService.cs:125-178`

**Evidence:**
```csharp
public async Task<DemoQueryResult> ExecuteQueryAsync(
    string slug, Guid sessionId, string query, CancellationToken ct = default)
{
    // ...
    var session = await _db.DemoSessions
        .FirstOrDefaultAsync(s => s.Id == sessionId && s.Status == DemoSessionStatus.Active, ct);
    if (session is null) return new DemoQueryResult(false, "session_not_found");
    // NO CHECK: session.VisitorId == caller's visitorId
    // NO CHECK: session.ProjectId matches slug's project (checked later, but ownership not verified)
```

**Impact:** Any anonymous caller who obtains a valid `sessionId` (GUID) can execute queries against that session, bypassing the per-session rate limits and query caps. Session IDs are GUIDs (128-bit), making brute-force impractical, but session IDs may leak via browser history, logs, or shared URLs. The `CloseSessionAsync` method correctly verifies `VisitorId`, but `ExecuteQueryAsync` does not.

**Remediation:** Add a `visitorId` parameter to `ExecuteQueryAsync` and verify `session.VisitorId == visitorId` before processing the query. Update `DemoController.Query` to accept and pass the visitor ID.

---

### MED-01: SSRF TOCTOU — DNS Rebinding Between Session Creation and Query Execution

**File:** `ProjectService.Infrastructure/Services/DemoService.cs:248-282` (validation) and `332-382` (proxy execution)

**Evidence:**
```csharp
// Session creation: SSRF guard validates DNS resolution
var ssrfError = await ValidateTargetUrlAsync(targetUrl, ct);  // Resolves DNS, checks IPs

// Query execution (later): NO re-validation
var result = await ProxyQueryAsync(session.TargetUrl!, query, fallbackMessage, ct);
// ProxyQueryAsync does NOT call ValidateTargetUrlAsync again
```

**Impact:** The SSRF guard resolves the target hostname and rejects private IPs at session creation. However, DNS records can change between session creation and query execution (DNS rebinding attack). An attacker who controls the DNS for a domain could first return a public IP (passing validation), then switch to `127.0.0.1` or `169.254.169.254` (cloud metadata) before the query is executed. The `ProxyQueryAsync` method does not re-validate the resolved IP at query time.

**Remediation:** Re-validate the target URL (including DNS resolution) inside `ProxyQueryAsync` immediately before the HTTP call, or pin the resolved IP address and use it directly with a custom `HttpClient` handler that bypasses DNS.

---

### MED-02: Demo Proxy Reads Full Response Body Before Truncation

**File:** `ProjectService.Infrastructure/Services/DemoService.cs:341-343`

**Evidence:**
```csharp
var body = await response.Content.ReadAsStringAsync(ct);
if (body.Length > MaxResponseBytes)
    body = body[..MaxResponseBytes];
```

**Impact:** The code reads the **entire** upstream response into memory as a string, then truncates to 64 KB. A malicious or compromised demo backend could return a multi-gigabyte response, causing memory exhaustion and denial of service. The `MaxResponseBytes` constant (64 KB) is only enforced **after** the full body is already in memory.

**Remediation:** Stream the response with a hard byte limit. Use `response.Content.ReadAsStreamAsync()` and read at most `MaxResponseBytes + 1` bytes, then truncate. Alternatively, use `HttpCompletionOption.ResponseHeadersRead` and read the stream with a bounded buffer.

---

### MED-03: Preview Token Use-Count Race Condition

**File:** `ProjectService.Infrastructure/Services/ProjectQueryService.cs:94-108`

**Evidence:**
```csharp
var previewToken = await _db.PreviewTokens.AsNoTracking()
    .FirstOrDefaultAsync(t => t.Token == token && t.ExpiresAt > now && t.UseCount < t.MaxUses, ct);
// ...
var tracked = await _db.PreviewTokens.FirstOrDefaultAsync(t => t.Id == previewToken.Id, ct);
if (tracked is not null)
{
    tracked.UseCount++;
    if (tracked.UseCount >= tracked.MaxUses) tracked.UsedAt = now;
    await _db.SaveChangesAsync(ct);
}
```

**Impact:** The use-count check (`UseCount < MaxUses`) and increment are not atomic. Two concurrent requests with the same token can both pass the check before either increments, allowing the token to exceed `MaxUses`. With `MaxUses = 50`, this is a minor bypass, but the pattern is unsafe.

**Remediation:** Use an atomic SQL update: `UPDATE preview_tokens SET use_count = use_count + 1 WHERE id = @id AND use_count < max_uses AND expires_at > now RETURNING use_count`. Or use EF Core's concurrency token on `UseCount`.

---

### MED-04: Legacy Shared API Key Still Accepted for Event Ingest and Outbox

**File:** `ProjectService.API/Controllers/InterServiceAuth.cs:56-59` and `EventsController.cs:103-107`

**Evidence:**
```csharp
// InterServiceAuth.cs
if (!string.IsNullOrWhiteSpace(legacyKey) && FixedTimeEquals(presentedKey, legacyKey))
{
    return true;  // identity = "" (empty)
}

// EventsController.cs
if (identity.Length > 0 && identity != "auth-service")
{
    return StatusCode(403, ...);
}
// identity == "" (legacy key) passes through!
```

**Impact:** The legacy shared `INTER_SERVICE_API_KEY` yields an empty identity (`""`). For event ingest, the check `identity.Length > 0 && identity != "auth-service"` means legacy-key callers bypass the producer restriction. Any service with the legacy key can inject events as if it were auth-service. For outbox endpoints, `BindConsumer` returns the requested consumer for legacy-key callers, allowing impersonation of any allowed consumer.

**Remediation:** Deprecate and remove the legacy shared key. Require per-consumer keys for all inter-service endpoints. If migration is still needed, log a warning when the legacy key is used and set a sunset date.

---

### LOW-01: JWKS Keys Fetched Once at Startup — No Rotation Support

**File:** `ProjectService.API/Program.cs:136-160`

**Evidence:** JWKS keys are fetched once during `Program.cs` execution. If auth-service rotates its signing keys, project-service will reject valid tokens until restarted.

**Remediation:** Implement a `ConfigurationManager`-based JWKS fetcher with automatic refresh, or use `Microsoft.IdentityModel.Protocols.OpenIdConnect` which handles key rotation natively.

---

### LOW-02: LIKE Wildcard Injection in Search

**File:** `ProjectService.Infrastructure/Services/ProjectQueryService.cs:162-165`

**Evidence:**
```csharp
q = q.Where(p =>
    EF.Functions.ILike(p.Name, $"%{term}%") ||
    EF.Functions.ILike(p.Description, $"%{term}%") ||
    (p.Tags != null && EF.Functions.ILike(p.Tags, $"%{term}%")));
```

**Impact:** User-supplied `term` is interpolated directly into the LIKE pattern. Characters `%` and `_` act as wildcards, allowing attackers to craft queries that match more rows than intended (e.g., `%` matches everything). This is not SQL injection (EF parameterizes), but can cause performance degradation or unexpected result sets.

**Remediation:** Escape `%`, `_`, and `\` in the search term before interpolation, or use PostgreSQL's `websearch_to_tsquery` for full-text search.

---

### LOW-03: Media Upload Buffers Entire File to Memory

**File:** `ProjectService.Infrastructure/Services/MediaService.cs:36-40`

**Evidence:**
```csharp
var buffer = new MemoryStream();
await content.CopyToAsync(buffer, ct);
buffer.Position = 0;
if (!SniffMatches(buffer, contentType)) return (null, "content_type_mismatch");
buffer.Position = 0;
```

**Impact:** The entire uploaded file (up to 10 MB) is buffered in memory for magic-byte sniffing. Under concurrent uploads, this can cause memory pressure. The 10 MB cap limits individual impact, but 100 concurrent 10 MB uploads = 1 GB memory.

**Remediation:** Sniff only the first 12 bytes (already done in `SniffMatches`), then stream the rest directly to ImageKit without buffering the full file. Or use a temporary file on disk for large uploads.

---

### LOW-04: Demo Session VisitorId Not Validated as UUID

**File:** `ProjectService.Infrastructure/Services/DemoService.cs:52-53`

**Evidence:**
```csharp
if (string.IsNullOrWhiteSpace(visitorId) || visitorId.Length > 100)
    return new DemoSessionResult(false, "invalid_visitor_id");
```

**Impact:** `VisitorId` is accepted as any string up to 100 characters. The design doc recommends UUID, but the code does not enforce it. Non-UUID visitor IDs could be used for session fixation or enumeration if the format is predictable.

**Remediation:** Validate that `VisitorId` is a valid GUID or enforce a specific format (e.g., UUID v4). Reject non-conforming values.

---

### LOW-05: ProjectQueryService Loads All Published Projects for Prev/Next

**File:** `ProjectService.Infrastructure/Services/ProjectQueryService.cs:65-70`

**Evidence:**
```csharp
var allOrdered = await _db.Projects.AsNoTracking()
    .Where(p => p.Status == ProjectStatus.Published)
    .OrderBy(p => p.SortOrder)
    .ThenByDescending(p => p.PublishedAt)
    .Select(p => new { p.Id, p.Slug, p.Name })
    .ToListAsync(ct);
```

**Impact:** Every detail-page request loads **all** published projects into memory to compute prev/next. With 11 seed projects this is trivial, but at scale (1000+ projects) this becomes a performance bottleneck. Not a security issue, but a scalability concern.

**Remediation:** Use a window function or two separate queries (one for prev, one for next) with `ORDER BY` and `LIMIT 1`.

---

### INFO-01: CSRF Disabled in Development Mode

**File:** `ProjectService.API/Program.cs:99-107`

**Evidence:**
```csharp
if (!isDevelopment)
{
    builder.Services.AddApiPilotCsrf();
}
else
{
    Console.WriteLine("Development mode: CSRF protection disabled for API testing");
}
```

**Impact:** CSRF protection is disabled in Development. This is acceptable for local development but must never be enabled in production. The code correctly gates it behind `!isDevelopment`.

**Status:** Acceptable — ensure `ASPNETCORE_ENVIRONMENT=Production` in production deployments.

---

### INFO-02: Security Headers Middleware CSP is Restrictive

**File:** `ProjectService.API/Middleware/SecurityHeadersMiddleware.cs:24`

**Evidence:**
```csharp
headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
```

**Impact:** The CSP `default-src 'none'` is appropriate for a pure API service. No XSS risk from API responses. `X-Frame-Options: DENY` and `frame-ancestors 'none'` prevent clickjacking.

**Status:** Good practice.

---

### INFO-03: Dockerfile Runs as Non-Root User

**File:** `services/project-service/Dockerfile:19`

**Evidence:**
```dockerfile
USER $APP_UID
```

**Impact:** The container runs as a non-root user, reducing the blast radius of container escapes.

**Status:** Good practice.

---

## Positive Security Practices Observed

1. **Admin-only writes** — All `/api/v1/admin/*` endpoints require `[Authorize(Policy = "Admin")]` with `AdminOnlyHandler` double-checking `IAuthContext.IsAdmin`.
2. **Transactional outbox** — Domain mutations, audit logs, and outbox events commit in a single resilient transaction.
3. **Per-consumer API keys** — Inter-service auth uses per-service keys with fixed-time comparison and identity binding.
4. **SSRF guard** — Demo proxy targets validated for HTTPS-only, no credentials, no private IPs, optional domain allowlist.
5. **JSONB validation** — `ProjectJsonValidator` rejects malformed JSON, invalid types, non-HTTPS URLs, out-of-range limits on write.
6. **Magic-byte upload sniffing** — `MediaService.SniffMatches` verifies file signatures against declared content types.
7. **Rate limiting** — Redis sliding-window limiter with in-memory fallback; per-IP and per-session limits on demo endpoints.
8. **Optimistic concurrency** — `version` column + `expectedVersion` on updates prevents lost updates.
9. **Soft deletes** — Projects archive, media soft-deletes; audit trail preserved.
10. **Security headers** — `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy`, restrictive CSP.
11. **JWT secret enforcement** — `JWT_SECRET` minimum 32 characters enforced at boot; HS256 fallback disabled when JWKS is configured.
12. **Forwarded headers** — `ForwardLimit = 1` with optional `FORWARDED_HEADERS_KNOWN_PROXIES` for proxy trust.
13. **Request size limits** — Kestrel 10 MB global, EventsController 1 MB specific.
14. **Audit logging** — Every admin mutation writes `project_audit_log` with actor, action, summary, IP, and field diff.

---

## Remediation Priority

| Priority | Finding | Effort | Risk if Unfixed |
|---|---|---|---|
| P0 | HIGH-01: Redis SSL cert validation | Low | MITM on Redis → cache poisoning, rate-limit bypass |
| P0 | HIGH-02: Demo session ownership | Low | Session hijacking, rate-limit bypass |
| P1 | MED-01: SSRF TOCTOU | Medium | Cloud metadata access, internal network scanning |
| P1 | MED-02: Demo proxy memory exhaustion | Low | DoS via large upstream responses |
| P1 | MED-03: Preview token race | Low | Token use-count bypass (minor) |
| P1 | MED-04: Legacy API key | Medium | Consumer impersonation, event injection |
| P2 | LOW-01: JWKS rotation | Medium | Token rejection after key rotation |
| P2 | LOW-02: LIKE wildcard | Low | Performance degradation, unexpected results |
| P2 | LOW-03: Media memory buffering | Low | Memory pressure under concurrent uploads |
| P2 | LOW-04: VisitorId format | Low | Session fixation (minor) |
| P3 | LOW-05: Prev/next performance | Low | Scalability bottleneck |

---

## Coverage Matrix (OWASP ASVS Level 2)

| Category | Status | Notes |
|---|---|---|
| Authentication | ✅ Pass | JWT with JWKS RS256, HS256 fallback gated, secret length enforced |
| Authorization | ✅ Pass | Admin policy + AdminOnlyHandler, resource-based handlers present |
| Session Management | ⚠️ Partial | Demo sessions lack ownership verification (HIGH-02) |
| Access Control | ✅ Pass | Admin-only writes, public reads filtered by status |
| Input Validation | ✅ Pass | JSONB schema validation, slug regex, length limits |
| Output Encoding | ✅ Pass | API returns JSON; no HTML rendering |
| Cryptography | ⚠️ Partial | Redis SSL cert validation disabled (HIGH-01) |
| Error Handling | ✅ Pass | Generic error messages, no stack traces in responses |
| Data Protection | ✅ Pass | Soft deletes, audit trail, no PII in logs |
| Communication Security | ⚠️ Partial | HTTPS enforced, but Redis SSL validation bypassed |
| Malicious Code | ✅ Pass | No eval, no dynamic code execution |
| Business Logic | ⚠️ Partial | Demo session ownership missing, preview token race |
| Files and Resources | ✅ Pass | Magic-byte sniffing, size limits, filename sanitization |
| API and Web Service | ✅ Pass | Rate limiting, request size limits, security headers |
| Configuration | ✅ Pass | Secrets via env vars, .env gitignored, no hardcoded secrets |

---

## Conclusion

The project-service demonstrates **above-average security hygiene** for a .NET microservice. The two high-severity findings (Redis SSL validation, demo session ownership) are straightforward to fix and should be prioritized. The medium findings (SSRF TOCTOU, memory exhaustion, legacy API key) require moderate effort but significantly improve the security posture. No critical vulnerabilities were found.

**Recommended next steps:**
1. Fix HIGH-01 and HIGH-02 immediately (both are low-effort, high-impact).
2. Address MED-01 through MED-04 in the next sprint.
3. Re-run this audit after fixes to verify remediation.
