# Required Environment Values — Setup Checklist

Every value you must supply, per service. Copy each service's `.env.example`
to `.env` and fill in the `CHANGE_ME` / empty values. **Never commit `.env`.**

Legend: 🔴 required · 🟡 required in production · ⚪ optional

---

## Shared across all services (keep in sync)

| Variable | Services | Notes |
| -------- | -------- | ----- |
| `DATABASE_URL` | all | PostgreSQL DSN (Neon in prod). Each service uses its own schema/role. |
| `JWT_SECRET` | auth, blog, landing, notification, ai-studio | 🔴 Min 32 chars, high entropy. Shared HS256 fallback secret. |
| `JWT_ISSUER` | all | `auth-service` |
| `JWT_AUDIENCE` | all | `portfolio-api` |
| `JWKS_URL` | blog, landing, notification, ai-studio | 🟡 `https://<auth-service-host>/.well-known/jwks.json` — enables RS256 verification. |
| `JWT_ALLOW_HS256` | all consumers + auth | 🟡 Set `false` **only after** `JWT_RSA_PRIVATE_KEY` is set on auth-service and all clients hold RS256 tokens. Default `true`. |
| `INTER_SERVICE_API_KEY` | all | 🔴 Shared `X-Api-Key` for service-to-service calls. Per-consumer keys (`INTER_SERVICE_API_KEY_<NAME>`) supported. |
| `REDIS_HOST` / `REDIS_PORT` / `REDIS_PASSWORD` / `REDIS_USER` / `REDIS_DB` | all | Aiven Redis in prod. |
| `CORS_ALLOWED_ORIGINS` | blog, landing, ai-studio | 🟡 Comma-separated real frontend origins. Empty = no browser access. |

---

## auth-service (`services/auth-service/AuthService.API/.env`)

| Variable | Req | Notes |
| -------- | --- | ----- |
| `JWT_SECRET` | 🔴 | Min 32 chars. |
| `JWT_RSA_PRIVATE_KEY` | 🟡 | PEM or base64-PEM RSA private key → enables RS256 signing + JWKS endpoint. Generate: `openssl genrsa 2048`. |
| `JWT_ALLOW_HS256` | 🟡 | `false` to sunset HS256 (after RS256 rollout). |
| `JWT_EXPIRY_MINUTES` | 🔴 | e.g. `60`. |
| `ADMIN_MASTER_KEY` | 🔴 | Master key for admin register/reset/restore. |
| `ADMIN_ALLOWED_KEYS` | ⚪ | Comma-separated extra admin keys. |
| `GATEWAY_SECRET` | 🟡 | `X-Gateway-Secret` enforced by `GatewaySecretMiddleware` in Production. |
| `GOOGLE_CLIENT_ID` / `GOOGLE_CLIENT_SECRET` / `GOOGLE_CALLBACK_URL` | 🟡 | OAuth. **`GOOGLE_CALLBACK_URL` is now REQUIRED in production** — no Host-header fallback. |
| `GITHUB_CLIENT_ID` / `GITHUB_CLIENT_SECRET` / `GITHUB_CALLBACK_URL` | 🟡 | Same — required in production. |
| `CLOUDINARY_CLOUD_NAME` / `CLOUDINARY_API_KEY` / `CLOUDINARY_API_SECRET` | 🟡 | Avatar uploads. |
| `ENABLE_SWAGGER` + `SWAGGER_ADMIN_USER` / `SWAGGER_ADMIN_PASSWORD` | ⚪ | Keep `false`/unset in prod. |

## blog-service (`services/blog-service/BlogService.API/.env`)

| Variable | Req | Notes |
| -------- | --- | ----- |
| `JWT_SECRET`, `JWKS_URL`, `JWT_ALLOW_HS256` | 🔴/🟡 | As above. |
| `IMAGEKIT_*` | 🟡 | Media uploads. |
| `EXTERNAL_CORS_ALLOWED_ORIGINS` | ⚪ | Origins for `/api/v1/external/*`. |
| `ENABLE_SWAGGER`, `SWAGGER_ADMIN_*` | ⚪ | Gated Swagger. |

## landing-page-service (`services/landing-page-service/LandingPageService.API/.env`)

| Variable | Req | Notes |
| -------- | --- | ----- |
| `JWT_SECRET`, `JWKS_URL`, `JWT_ALLOW_HS256` | 🔴/🟡 | As above. |
| `IMAGEKIT_*` | 🟡 | Media uploads. |
| `CORS_ALLOWED_ORIGINS` | 🟡 | Real frontend domain(s). |
| `ENABLE_SWAGGER`, `SWAGGER_ADMIN_*` | ⚪ | Gated Swagger. |

## risk-service (`services/risk-service/RiskService.API/.env`)

| Variable | Req | Notes |
| -------- | --- | ----- |
| `INTER_SERVICE_API_KEY` (+ per-consumer `INTER_SERVICE_API_KEY_*`) | 🔴 | X-Api-Key only — no JWT. Fail-closed if unset. |
| `DATABASE_URL`, `REDIS_*` | 🔴 | As above. |

## notification-service (`services/notification-service/.env`)

| Variable | Req | Notes |
| -------- | --- | ----- |
| `JWT_SECRET`, `JWKS_URL`, `JWT_ALLOW_HS256` | 🔴/🟡 | WebSocket + REST JWT auth. |
| `INTER_SERVICE_API_KEY` (+ per-consumer keys) | 🔴 | Outbox/event ingestion. |
| `AUTH_SERVICE_URL` | 🔴 | Outbox polling target. |
| `ALLOWED_ORIGINS` | 🟡 | CORS allowlist. |
| `SWAGGER_ADMIN_*`, `ENABLE_SWAGGER` | ⚪ | Gated Swagger. |
| `KAFKA_*` / `RABBITMQ_*` | ⚪ | Only if broker integrations enabled. |

## ai-studio (`services/ai-studio/.env`)

| Variable | Req | Notes |
| -------- | --- | ----- |
| `DATABASE_URL` | 🔴 | `postgresql+asyncpg://` DSN, `ai_studio` schema role. |
| `JWT_SECRET`, `JWKS_URL`, `JWT_ALLOW_HS256` | 🔴/🟡 | As above. |
| `INTER_SERVICE_API_KEY` | 🔴 | Outbox/blog handoff calls. |
| `AI_RUN_WORKERS` | 🟡 | `false` on web service, `true` on `ai-studio-workers` (set in `render.yaml`). |
| `OPENAI_API_KEY` / `ANTHROPIC_API_KEY` / `GROQ_API_KEY` | 🟡 | Platform-funded models; empty = disabled. |
| `BYOK_MASTER_KEY` | 🟡 | 32-byte key, 64-hex or base64 (`openssl rand -hex 32`). Encrypts user BYOK keys. |
| `BLOG_SERVICE_URL` / `RISK_SERVICE_URL` | 🔴 | Downstream calls. |
| `FREE_DAILY_TOKENS` / `FREE_MONTHLY_TOKENS` / `FREE_DAILY_JOBS` | ⚪ | Free-tier quotas. |
| `CORS_ALLOWED_ORIGINS` | 🟡 | Browser origins. |

## ai-search-service (`services/ai-search-service/.env`)

| Variable | Req | Notes |
| -------- | --- | ----- |
| `DATABASE_URL` | 🔴 | `postgresql+asyncpg://` DSN, `ai_search` schema role. |
| `JWT_SECRET`, `JWKS_URL`, `JWT_ALLOW_HS256` | 🔴/🟡 | Admin JWT validation (same as ai-studio). |
| `INTER_SERVICE_API_KEY` | 🔴 | Knowledge push API + notification ingest. |
| `PROVIDER_KEY_MASTER_KEY` | 🟡 | Fernet key for DB-stored provider credentials (`python -c "from cryptography.fernet import Fernet; print(Fernet.generate_key().decode())"`). |
| `EMBEDDING_DIMENSIONS` | 🟡 | Must match the enabled embedding model (default 1536). Changing requires migration + reindex. |
| `OPENAI_API_KEY` / `GROQ_API_KEY` / `OPENROUTER_API_KEY` / … | 🟡 | Env-fallback provider keys; admin can also add encrypted keys via `/admin`. |
| `BLOG_SERVICE_URL` / `RISK_SERVICE_URL` / `NOTIFICATION_SERVICE_URL` | 🔴/🟡 | Downstream calls. |
| `SITE_BASE_URL` | 🟡 | Public site base for result links. |
| `CORS_ALLOWED_ORIGINS` | 🟡 | Browser origins (widget). |

## search-service (`services/search-service/.env` or `SearchService.API/.env`)

| Variable | Req | Notes |
| -------- | --- | ----- |
| `JWT_SECRET` | 🔴 | Shared HS256 secret (same as other .NET services). |
| `DATABASE_URL` | 🔴 | PostgreSQL DSN (`Host=...;...` or `postgresql://` URI). |
| `REDIS_URL` | 🔴 | Redis connection (`host:port` or full URL). |
| `INTER_SERVICE_API_KEY` | 🔴 | `X-Api-Key` for `POST /api/v1/index/events` + `/api/v1/outbox/*`. Must match producers. |
| `JWT_ISSUER` / `JWT_AUDIENCE` | 🟡 | Defaults `search-service` / `portfolio-api`. |
| `JWT_EXPIRY_MINUTES` | ⚪ | Default 60. |
| `CORS_ALLOWED_ORIGINS` / `EXTERNAL_CORS_ALLOWED_ORIGINS` | 🟡 | Comma-separated browser origins. |
| `ASPNETCORE_ENVIRONMENT` / `ASPNETCORE_URLS` | ⚪ | Default port 5298. |
| `SEARCH_OUTBOX_POLL_SECONDS` / `SEARCH_OUTBOX_BATCH_SIZE` | ⚪ | Outbox worker tuning (defaults 5s / 10). |
| `SEARCH_RECONCILIATION_INTERVAL_MINUTES` | ⚪ | Reconciliation worker interval (default 60). |

## api-gateway (`api-gateway` — env at runtime, not .env)

| Variable | Req | Notes |
| -------- | --- | ----- |
| `AUTH_SERVICE_HOST` | 🔴 | Upstream hostname for `/api/v1/`. |
| `NOTIFICATION_SERVICE_HOST` | 🔴 | Upstream for `/api/notifications/`. |
| `GATEWAY_SECRET` | 🔴 | Injected as `X-Gateway-Secret` to auth-service. |

> **Note:** the gateway container now runs as the `nginx` user. If Render
> rejects binding port 80, change `listen 80` → `listen 8080` in
> `api-gateway/nginx.conf` and set the Render port accordingly.

---

## Post-deploy verification checklist

1. `JWT_RSA_PRIVATE_KEY` set on auth-service → RS256 tokens issued, JWKS live at `/.well-known/jwks.json`.
2. `JWKS_URL` set on all consumers → RS256 tokens verify.
3. `GOOGLE_CALLBACK_URL` / `GITHUB_CALLBACK_URL` set → OAuth works in production.
4. `CORS_ALLOWED_ORIGINS` / `ALLOWED_ORIGINS` = real frontend domain(s) only.
5. `AI_RUN_WORKERS=false` on ai-studio web; `true` on ai-studio-workers.
6. After a soak period with zero HS256 tokens in logs → set `JWT_ALLOW_HS256=false` everywhere.
