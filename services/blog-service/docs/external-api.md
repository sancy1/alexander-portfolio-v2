# Blog Service — External API Guide

Base URL: `https://<host>/api/v1/external`

Server-to-server API for managing your own blog content programmatically.
Personal API keys **never** grant admin privileges — every key acts as its owner (`type=user`).

---

## 1. Authentication

Send your key in the `X-API-Key` header on every request:

```
X-API-Key: bp_live_<publicKeyId>_<secret>
```

- Keys are created via the dashboard (`POST /api/v1/me/api-keys`) — the full secret is shown **once**.
- Format: `bp_{env}_{publicKeyId}_{secret}` where `env` is `live` or `test`.
- Keys can be rotated (overlap window), suspended, revoked, and restricted by IP CIDR allowlist.
- Key management endpoints are **JWT-only** — never accessible via API key.

### Errors

| Status | Meaning |
|--------|---------|
| 401 | Missing, malformed, expired, revoked, suspended, or IP-blocked key |
| 403 | Valid key but missing required scope |
| 404 | Resource not found or not owned by the key's user |
| 409 | Conflict (e.g. duplicate slug) |
| 429 | Rate limit exceeded — see §4 |

All errors return `{ "error": "<code>", ... }`.

---

## 2. Scopes

| Scope | Grants |
|-------|--------|
| `posts:read` | List/get own posts, public feed reads |
| `posts:write` | Create/update/delete own posts, publish, schedule |
| `comments:read` | List comments on own posts |
| `comments:write` | Reply to / moderate comments |
| `media:read` | List own media assets |
| `media:upload` | Upload media |
| `media:delete` | Delete own media |
| `taxonomy:read` | List categories/tags |
| `taxonomy:write` | Create categories/tags |
| `analytics:read` | Own analytics |
| `profile:read` | Own public profile |
| `profile:write` | Update own profile |

Unknown scopes are silently dropped at creation. There is no wildcard or admin scope.

---

## 3. Endpoints

### Posts — `/posts`

| Method | Path | Scope | Notes |
|--------|------|-------|-------|
| GET | `/posts` | `posts:read` | Cursor pagination (`cursor`, `limit` ≤ 100) |
| POST | `/posts` | `posts:write` | **Idempotency-Key required** |
| GET | `/posts/{id}` | `posts:read` | Own posts only |
| PUT | `/posts/{id}` | `posts:write` | **Idempotency-Key required** |
| DELETE | `/posts/{id}` | `posts:write` | Soft delete |
| POST | `/posts/{id}/publish` | `posts:write` | **Idempotency-Key required** |
| POST | `/posts/{id}/schedule` | `posts:write` | Body: `{ "publishAt": "<iso8601>" }`, **Idempotency-Key required** |

### Comments — `/comments`

| Method | Path | Scope | Notes |
|--------|------|-------|-------|
| GET | `/comments?postId=` | `comments:read` | |
| POST | `/comments` | `comments:write` | **Idempotency-Key required** |
| POST | `/comments/{id}/moderate` | `comments:write` | Body: `{ "status": "approved"\|"spam"\|"deleted" }` |
| DELETE | `/comments/{id}` | `comments:write` | |

### Media — `/media`

| Method | Path | Scope | Notes |
|--------|------|-------|-------|
| GET | `/media` | `media:read` | Cursor pagination |
| POST | `/media` | `media:upload` | `multipart/form-data`, field `file`; **Idempotency-Key required** |
| DELETE | `/media/{id}` | `media:delete` | Removes from ImageKit + DB |

Limits: JPEG/PNG/GIF/WebP only, max **10 MB**. Files are stored in ImageKit folder `blog`.
Filename is sanitized server-side; `altText` optional.

### Taxonomy — `/categories`, `/tags`

| Method | Path | Scope |
|--------|------|-------|
| GET | `/categories`, `/tags` | `taxonomy:read` |
| POST | `/categories`, `/tags` | `taxonomy:write` |

### Analytics — `/analytics`

| Method | Path | Scope |
|--------|------|-------|
| GET | `/analytics/summary` | `analytics:read` |
| GET | `/analytics/posts` | `analytics:read` |

### Profile — `/profile`

| Method | Path | Scope |
|--------|------|-------|
| GET | `/profile` | `profile:read` |
| PUT | `/profile` | `profile:write` |

---

## 4. Rate Limits

Tiers are admin-assignable per key (`rate_limit_tier`):

| Tier | Per minute | Per day |
|------|-----------|---------|
| `free` (default) | 60 | 1,000 |
| `standard` | 300 | 10,000 |
| `trusted` | 1,000 | 100,000 |

Additional fixed dimensions:

- **Per-IP**: 300/min across all keys
- **Per-user**: account quota shared across ALL of a user's keys
- **Expensive ops** (media upload, publish, schedule): 10/min per key
- **Auth attempts**: 60/min per IP (brute-force protection)

### 429 response

```json
{ "error": "rate_limited", "limit": "key_per_minute", "retryAfter": 60 }
```

Headers: `Retry-After`, `X-RateLimit-Limit`, `X-RateLimit-Remaining`.

### Abuse escalation

- 10 rate-limit hits in 5 min → key auto-suspended **15 min**
- 50 hits in 1 hour → suspended **24 h** + risk-service event
- Suspended keys return 401 until resumed by the owner/admin.

---

## 5. Idempotency

All write endpoints (POST/PUT/DELETE that mutate) require an `Idempotency-Key` header:

```
Idempotency-Key: <unique-string, e.g. UUID>
```

- Same key + same route within **24 h** → stored response replayed (no duplicate effect).
- Same key + different route → `409 idempotency_conflict`.
- Missing key on a write → `400 idempotency_key_required`.

Safe to retry on network failure — use a new key only for a genuinely new operation.

---

## 6. Examples

### Create a draft post

```bash
curl -X POST https://<host>/api/v1/external/posts \
  -H "X-API-Key: bp_live_..." \
  -H "Idempotency-Key: $(uuidgen)" \
  -H "Content-Type: application/json" \
  -d '{"title":"Hello","slug":"hello","bodyMarkdown":"# Hi","status":"draft"}'
```

### Upload an image

```bash
curl -X POST https://<host>/api/v1/external/media \
  -H "X-API-Key: bp_live_..." \
  -H "Idempotency-Key: $(uuidgen)" \
  -F "file=@cover.png" \
  -F "altText=Cover image"
```

### Publish

```bash
curl -X POST https://<host>/api/v1/external/posts/<id>/publish \
  -H "X-API-Key: bp_live_..." \
  -H "Idempotency-Key: $(uuidgen)"
```

---

## 7. Security notes

- Hash comparison is constant-time; keys are HMAC-SHA256 hashed at rest (peppered).
- Revoked/suspended/expired keys are rejected immediately.
- Optional CIDR allowlist per key (`POST /api/v1/me/api-keys/{id}/ip-rules`).
- CORS: browser origins restricted via `EXTERNAL_CORS_ALLOWED_ORIGINS` (default: none).
  Server-to-server clients are unaffected.
- All key lifecycle + usage is audit-logged (`api_key_audit_logs`).
