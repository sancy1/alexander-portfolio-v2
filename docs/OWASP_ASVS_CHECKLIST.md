# OWASP ASVS Level 2 — Security Checklist (S43)

Scope: blog-service, ai-studio, risk-service, auth-service, landing-page, notification, api-gateway.

## Authentication & session
- [x] JWT: RS256 via JWKS (`/.well-known/jwks.json`) with HS256 fallback during migration (S42)
- [x] `exp` required; `ClockSkew = 0`; iss/aud validated on all services
- [x] Token revocation via Redis blacklist (auth-service `TokenBlacklistService`)
- [x] HttpOnly cookie + Bearer fallback (auth-service hybrid extraction)
- [ ] Pentest: token replay across services — verify `aud`/`iss` enforced per service

## Authorization
- [x] Policy-based: `AdminOnly`, `UserOrAdmin`, `OwnerOnly` (blog); `user_type == "admin"` (ai-studio)
- [x] Inter-service: `X-Api-Key` (`INTER_SERVICE_API_KEY`) — risk/blog internal endpoints
- [x] External API: scoped `X-API-Key` + per-scope authorization (S28)
- [ ] Verify no endpoint trusts client-supplied `user_id`/`author_id` without ownership check

## API keys & BYOK (S43 pentest focus)
- [ ] **Exfiltration:** BYOK keys encrypted at rest (`byok_master_key` envelope); verify ciphertext never returned by any endpoint; verify `GET /api/v1/ai/byok` returns masked key only
- [ ] **Log leakage:** grep logs for `sk-`, `api_key`, `password`, `secret` — `SensitiveDataScrubber` (risk-service) + structlog filters (ai-studio)
- [ ] Key rotation: `byok_key_version` supports re-encrypt; test rotate path
- [ ] API key scopes: verify a `read`-scoped key cannot call `write` endpoints (contract tests exist — re-run)

## Input validation & injection
- [x] Parameterized queries everywhere (EF Core / SQLAlchemy `text()` with bound params)
- [x] Audio upload: magic-byte sniffing + size/duration caps (S40)
- [x] Image upload: content-type + size allowlist (S37)
- [x] SSRF: web fetch in research limited to http(s), size cap, redirect cap, timeout (S33)
- [ ] XSS: blog `body_html` sanitized server-side? verify `HtmlSanitizer` on publish path
- [ ] Prompt injection: system prompts separated from user content; no tool execution from model output

## Rate limiting & abuse
- [x] Risk velocity rules (`risk_rules` table) + suspensions
- [x] AI usage limits: daily jobs/tokens per user (`usage_ledger` + `UsageLimitExceeded`)
- [x] Voice daily quota (S40)
- [ ] Anomaly detection: `security_incidents` auto-open on volume spikes (S42) — tune thresholds post-beta

## Data protection
- [x] Secrets via env only; `.env` gitignored; no secrets in repo (verify with gitleaks in CI)
- [x] PII: `SensitiveDataScrubber` on risk signals; analytics stores actor_id only
- [ ] GDPR: user deletion propagates — verify `SocialUserPermanentlyDeleted` handler anonymizes posts/analytics

## Headers & transport
- [ ] Verify `Strict-Transport-Security`, `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` on all services (api-gateway)
- [ ] CORS: explicit origins only (no `*` with credentials)

## Findings log
| # | Finding | Severity | Status |
|---|---------|----------|--------|
| — | (populate during S43 pentest) | | |
