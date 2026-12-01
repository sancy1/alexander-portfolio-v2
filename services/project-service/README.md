# Project Service

Admin-curated **Projects Showcase** for the portfolio platform. Public visitors browse a
filterable, paginated grid of projects and rich per-project demo pages; only admins can
create, edit, publish, or delete projects.

- **Port:** `5296` (`ASPNETCORE_URLS`)
- **Stack:** .NET 10 / ASP.NET Core, EF Core 10 + Npgsql (PostgreSQL), ApiPilot 1.0.7,
  Portfolio.Resilience 0.9.0, JWT (JWKS RS256 + HS256 fallback), Redis (optional cache + rate limiting)
- **Schema:** `project` (isolated; no cross-schema FKs — auth references are logical UUIDs)
- **Design docs:** `docs/new tasks/project/plan.md`, `docs/new tasks/project/projects.md`

---

## 1. Feature Overview

### Public surface (anonymous)

| Feature | Endpoint | Description |
|---|---|---|
| Project grid | `GET /api/v1/projects` | Faceted listing: `tab`, `category`, `year`, `q` (search via PostgreSQL ILIKE on name/description/tags), `sort` (`latest`/`oldest`/`az`/`za`), `page`, `limit`. Returns items + server-computed facet counts (tab counts, category counts, distinct years) so the UI never hardcodes numbers. Only `status = published` rows are served. |
| Project detail | `GET /api/v1/projects/{slug}` | Full card + `content` jsonb (badges, capabilities, how-it-works, tech stack, screenshots, architecture, use cases) + `demo` jsonb (typed demo config) + SEO/links + **prev/next** neighbors + **related** projects (same category, max 4). |
| Preview | `GET /api/v1/projects/preview/{token}` | View a draft project via a time-limited preview token (24h, max 50 uses). No auth required — token is the credential. |
| Categories | `GET /api/v1/projects/categories` | Active categories with published-project counts for the sidebar nav. |
| Demo session | `POST /api/v1/projects/{slug}/demo/session` | Create an interactive demo session (visitor id + optional captcha + IP + UA tracked). Resolves demo type (`none`/`embed`/`iframe`/`proxy_chat`/`mock`) and SSRF-validates proxy targets. Reuses fresh sessions per visitor+project. |
| Demo query | `POST /api/v1/projects/{slug}/demo/query` | Execute a query against the project's demo backend (`proxy_chat`) or canned `mock` response. Returns `{ reply, citations?, fallback? }`. Session-scoped rate limits + query caps. |
| Demo close | `POST /api/v1/projects/{slug}/demo/close` | Close a session. |

### Admin surface (`Admin` JWT role only)

| Feature | Endpoint | Description |
|---|---|---|
| List all | `GET /api/v1/admin/projects?status=&page=&limit=` | Includes drafts/archived; optional status filter. |
| Get one | `GET /api/v1/admin/projects/{id}` | Full row incl. `content`/`seo`/`links` jsonb. |
| Create | `POST /api/v1/admin/projects` | Creates a **draft**. Validates slug format (`^[a-z0-9]+(-[a-z0-9]+)*$`), uniqueness, category existence, field lengths. |
| Update | `PUT /api/v1/admin/projects/{id}` | Full update; `expectedVersion` enables optimistic concurrency (`version_conflict` → 409). Emits `project.updated` with changed field names. |
| Patch | `PATCH /api/v1/admin/projects/{id}` | **Truly partial** update — null fields are left unchanged. Same optimistic concurrency + audit + outbox pipeline. |
| Delete | `DELETE /api/v1/admin/projects/{id}` | **Soft-delete** → `archived` (preserves audit/history). |
| Publish | `POST /api/v1/admin/projects/{id}/publish` | Sets `published` + `published_at`, writes a `project_versions` snapshot, emits `project.published`. Idempotent. |
| Unpublish | `POST /api/v1/admin/projects/{id}/unpublish` | Reverts to `draft`. |
| Archive | `POST /api/v1/admin/projects/{id}/archive` | Terminal `archived` state. |
| Versions | `GET /api/v1/admin/projects/{id}/versions` | Publish snapshots (metadata only). |
| Restore | `POST /api/v1/admin/projects/{id}/versions/{n}/restore` | Rollback project fields from a snapshot. |
| Audit | `GET /api/v1/admin/projects/audit?entityId=&limit=` | Append-only audit trail (all entity types). |
| Preview token | `POST /api/v1/admin/projects/{id}/preview` | Create a 24h draft preview token (max 50 uses). Invalidates previous unused tokens. |
| Demo stats | `GET /api/v1/admin/projects/{id}/demo-stats` | Demo session analytics: total/active/closed/blocked sessions, total queries, avg queries/session, last session time. |
| Categories CRUD | `GET/POST/PUT/DELETE /api/v1/admin/categories` | Admin-managed taxonomy; delete blocked while in use. |
| Media | `POST /api/v1/admin/media/upload`, `GET /api/v1/admin/media`, `DELETE /api/v1/admin/media/{id}` | ImageKit-hosted assets (folder `projects`): screenshots, demo images. Magic-byte content sniffing, 10 MB cap, soft-delete + remote cleanup. |

### Inter-service surface (API-key auth, `X-Api-Key`)

| Endpoint | Consumer | Purpose |
|---|---|---|
| `GET /api/v1/outbox/pending?consumer=&limit=` | `activity-service`, `notification-service`, `ai-studio` | Poll unprocessed outbox rows (per-consumer ack tracking via `outbox_message_consumers`). |
| `POST /api/v1/outbox/ack` | same | Acknowledge processed event ids per consumer. |
| `GET /api/v1/outbox/status?consumer=` | same | Per-consumer pending/processed counts. |
| `POST /api/v1/events/inbound` | `auth-service` (reserved) | Push-path event ingest → `inbox_messages` → handler registry (no handlers registered yet; pipeline is live for future producers). |

---

## 2. Architecture

```
ProjectService.API          HTTP surface: controllers, JWT auth, ApiPilot middleware,
│                           rate limiting, security headers, inter-service auth
├── Controllers/            ProjectsController (public), AdminProjectsController,
│                           AdminCategoriesController, DemoController, MediaController,
│                           OutboxController, EventsController, HealthController
├── Middleware/             RateLimitingMiddleware, SecurityHeadersMiddleware
├── Security/               AuthContextAccessor (JWT → IAuthContext),
│                           AuthorizationHandlers (AdminOnly, UserOrAdmin, OwnerOnly),
│                           SecurityEventLogger
├── DTOs/                   Request/response payloads
└── Adapters/               ApiPilotCorrelationContext

ProjectService.Application  Contracts + shared types
├── Interfaces/             IProjectQueryService, IProjectAdminService, ICategoryService,
│                           IDemoService, IAuthContext, IRateLimiter, IOutboxEmitter,
│                           IInboxProcessor, IEventHandler(Registry), ICorrelationContext,
│                           ISecurityEventLogger, IContentSanitizer
└── Common/                 DatabaseSettings, EventEnvelope

ProjectService.Domain       Pure entities (no dependencies)
└── Entities/               Project, ProjectCategory, ProjectVersion, ProjectAuditLog,
                            DemoSession, MediaAsset, OutboxMessage, OutboxMessageConsumer,
                            InboxMessage + enums (ProjectStatus, ProjectTab, DemoSessionStatus)

ProjectService.Infrastructure
├── Persistence/            AppDbContext (schema "project"), DatabaseConnectionManager,
│   ├── Configurations/     EF mappings + HasData seeds (4 categories, 11 projects)
│   └── Migrations/         EF Core migrations
├── Services/               ProjectQueryService, ProjectAdminService, CategoryService,
│                           DemoService, MediaService, ImageKitService
├── Outbox/                 OutboxEmitter (transactional outbox writer)
├── Inbox/                  InboxProcessor (dedup + dispatch)
├── Events/                 EventHandlerRegistry (empty — reserved)
├── Resilience/             ExecutionStrategyExtensions (ExecuteInResilientTransactionAsync)
├── Caching/                RedisConnectionManager, RedisStartupVerifier
├── Security/               RedisRateLimiter, HtmlContentSanitizer
└── Logging/                StructuredLogSink, StructuredMetricSink, SensitiveDataScrubber
```

### Request flow (admin write)

```
Admin JWT → [Authorize(Policy="Admin")] → AdminProjectsController
  → ProjectAdminService.UpdateAsync
    → validate (slug/category/lengths/expectedVersion)
    → ExecuteInResilientTransactionAsync:
        - mutate Project row (version++)
        - WriteAudit → project_audit_log
        - OutboxEmitter.EmitAsync → project.outbox_messages (project.updated)
        - SaveChanges
  → 200 OK
```

The outbox row commits **in the same transaction** as the domain change — no event is
ever lost or emitted without its mutation (transactional outbox pattern).

### Event flow (activity federation)

```
project-service.outbox_messages (project.* events)
  ↑ polled every 5s by activity-service SourceOutboxPollerJob
    (GET /api/v1/outbox/pending?consumer=activity-service, X-Api-Key)
  → activity.inbox_messages (dedup on eventId)
  → EventClassifier: "project-service|project.published" → writing/project_published
  → activity_events row → user feed
  → POST /api/v1/outbox/ack (per-consumer ack)
```

---

## 3. Data Model

Schema `project`. All timestamps `timestamptz`; jsonb columns for flexible payloads.

| Table | Purpose | Key columns |
|---|---|---|
| `projects` | Showcase projects | `slug` (unique), `name`, `description`, `tags`, `category_id`, `tab` (int enum), `year`, `is_featured`, `icon_key`, `hue_from`/`hue_to`, `sort_order`, `status` (int enum: draft/published/archived), `published_at`, `content` jsonb, `seo` jsonb, `links` jsonb, `demo` jsonb, `version` (optimistic concurrency), `created_by`/`updated_by` |
| `project_categories` | Admin-managed taxonomy | `name` (unique), `icon_key`, `sort_order`, `is_active` |
| `project_versions` | Publish snapshots | `project_id`, `version_number`, `snapshot` jsonb, `created_by`, `note` |
| `project_audit_log` | Append-only audit | `entity_type`, `entity_id`, `action`, `actor_id`, `summary`, `details` jsonb, `ip_address` |
| `demo_sessions` | Interactive demo tracking | `project_id`, `visitor_id`, `target_url`, `demo_type`, `query_count`, `status`, `ip_address`, `user_agent`, `created_at`/`last_active_at`/`closed_at` |
| `preview_tokens` | Draft preview tokens | `project_id`, `token` (unique), `created_by`, `expires_at`, `used_at`, `use_count`, `max_uses` |
| `media_assets` | ImageKit asset metadata | `owner_id` (admin), `file_name`, `content_type`, `file_size`, `imagekit_file_id` (unique), `url`, `thumbnail_url`, `folder`, `alt_text`, `is_active`, `deleted_at` |
| `outbox_messages` | Transactional outbox | `event_id` (unique), `event_type`, `routing_key`, `broker='api'`, `source_service='project-service'`, `payload` jsonb, retry/ack fields |
| `outbox_message_consumers` | Per-consumer ack | `outbox_message_id`, `consumer_id`, `processed_at` |
| `inbox_messages` | Inbound event staging | `event_id` (unique dedup), `event_type`, `source_service`, `payload` jsonb, `processed`, `retry_count` |

### `projects.content` jsonb shape (detail page)

```json
{
  "liveDemo":  { "type": "embed|iframe|proxy_chat|mock|none", "url": "...", "config": {} },
  "badges":    ["Live", "Real-time Data"],
  "capabilities": [{ "icon": "search", "label": "Real-time Search" }],
  "tryIt":     { "enabled": true, "placeholder": "Ask anything...", "endpoint": "https://...", "type": "proxy_chat" },
  "howItWorks":[{ "step": 1, "title": "Ask", "description": "..." }],
  "techStack": [{ "name": "LangChain", "icon": "cpu" }],
  "screenshots": [{ "url": "...", "caption": "..." }],
  "architecture": { "diagramUrl": "..." },
  "useCases":  [{ "title": "...", "description": "..." }]
}
```

`seo` jsonb: `{ title?, description?, ogImage?, canonicalUrl?, keywords? }`. `links` jsonb: `{ repoUrl?, liveUrl?, demoUrl? }`.

### `projects.demo` jsonb shape (typed demo config)

```json
{
  "type": "none|embed|iframe|proxy_chat|mock",
  "title": "Live Demo",
  "description": "Try the live demo",
  "url": "https://demo.example.com",
  "chat": {
    "placeholder": "Ask anything...",
    "systemPrompt": "You are a helpful assistant...",
    "maxTurns": 20,
    "rateLimitPerSession": 60,
    "endpoint": "https://api.example.com/chat",
    "allowedOrigins": ["https://example.com"]
  },
  "fallbackMessage": "Demo temporarily unavailable. Please try again later."
}
```

Validated on write by `ProjectJsonValidator` — rejects malformed JSON, invalid types,
non-HTTPS URLs, out-of-range limits, and oversized strings.

---

## 4. Security Model

- **Public reads** — `AllowAnonymous`; only `status = published` rows ever leave the service.
- **Admin writes** — `[Authorize(Policy = "Admin")]` on every `/api/v1/admin/*` endpoint;
  `AdminOnlyHandler` double-checks `IAuthContext.IsAdmin` (JWT `type`/`role` claim).
- **Optimistic concurrency** — `version` column + `expectedVersion` on update; mismatch → 409.
- **Slug immutability** — published projects cannot change `slug` (breaks SEO/links/prev-next).
- **JSONB validation** — `content`/`seo`/`links`/`demo` jsonb fields are schema-validated on write
  (`ProjectJsonValidator`): rejects malformed JSON, invalid types, non-HTTPS URLs, out-of-range limits.
- **Soft deletes** — projects archive, media soft-deletes; nothing is hard-deleted except empty categories.
- **Audit** — every mutation writes `project_audit_log` (actor, action, summary, field diff, IP) inside the same transaction.
- **Rate limiting** — `RateLimitingMiddleware`: `/api/v1/admin` 30/min, `/api/v1/projects/*` 30/min,
  `/api/v1/projects` 120/min (per-IP, Redis sliding window with in-memory fallback).
  Demo engine adds per-session limits (20 queries/session, 10/min, 60/hour) and
  per-visitor session creation limits (5/min).
- **SSRF guard** (`DemoService.ValidateTargetUrlAsync`) — demo proxy targets must be
  `https://`, no userinfo, no private/loopback/link-local/CGNAT IPs (DNS-resolved),
  optional `DEMO_ALLOWED_DOMAINS` allowlist.
- **Captcha** — demo session creation optionally requires a captcha token
  (Cloudflare Turnstile / hCaptcha) when `DEMO_CAPTCHA_SECRET` is set.
- **Inter-service auth** — per-consumer `X-Api-Key` (`INTER_SERVICE_API_KEY_<SERVICE>`)
  with fixed-time comparison; consumer identity is cryptographically bound.
- **Upload safety** — ImageKit uploads sniff magic bytes vs declared content-type,
  10 MB cap, filename sanitization.
- **Secrets** — JWT via JWKS (RS256) with HS256 fallback disabled when JWKS is configured;
  `JWT_SECRET` ≥ 32 chars enforced at boot.

---

## 5. Resilience

Portfolio.Resilience policies (outbound HTTP only — never own-DB queries):

| Policy | Used by | Retry | Circuit | Timeout | Bulkhead |
|---|---|---|---|---|---|
| `neon-database` | DB startup verifier | 10× exp backoff | 5 fail / 30s | 15s | — |
| `imagekit-api` | ImageKit upload/delete | 3× 200ms | 5 / 30s | 30s | — |
| `demo-proxy-api` | Demo query proxy | 2× 300ms | 3 / 60s | **8s** | 20 concurrent |
| `media-cdn-api` | Media/CDN fetch | 1× 200ms | 3 / 30s | 3s | — |
| `facet-cache-api` | Facet cache warm | 1× 100ms | 5 / 60s | 5s | — |

Database access uses EF Core `EnableRetryOnFailure` + `ExecuteInResilientTransactionAsync`
for all multi-write operations (domain change + audit + outbox in one transaction).

---

## 6. Configuration

See `ProjectService.API/.env.example`. Key variables:

| Variable | Purpose |
|---|---|
| `DATABASE_URL` | Neon Postgres connection (shared DB, `project` schema) |
| `JWT_SECRET` / `JWKS_URL` / `JWT_ISSUER` / `JWT_AUDIENCE` | JWT validation (same issuer as auth-service) |
| `INTER_SERVICE_API_KEY` | Legacy shared key (migration fallback) |
| `INTER_SERVICE_API_KEY_<SVC>` | Per-consumer keys; `INTER_SERVICE_API_KEY_PROJECT` is what activity-service presents when polling this service's outbox |
| `IMAGEKIT_PRIVATE_KEY` / `IMAGEKIT_FOLDER` | Media uploads (folder `projects`) |
| `DEMO_ALLOWED_DOMAINS` | Optional comma-separated allowlist for demo proxy targets |
| `DEMO_CAPTCHA_SECRET` | Captcha secret for demo session start (Turnstile/hCaptcha); empty = disabled |
| `REDIS_*` | Optional Redis for cache + rate limiting (falls back to in-memory) |
| `CORS_ALLOWED_ORIGINS` / `EXTERNAL_CORS_ALLOWED_ORIGINS` | Browser origins |
| `ENABLE_SWAGGER` / `SWAGGER_ADMIN_*` | Gated Swagger UI (basic auth) |

---

## 7. Seed Data

Two migrations ship reference data (`HasData`):

- **4 categories** — AI / ML (`cpu`), Web Application (`globe`), Backend (`server`), Full Stack (`layers`)
- **11 projects** — extracted from the frontend template (`projects.md` §2.3):
  ai-weather-rag, microservice-portfolio, ai-blog-assistant, code-explain-agent,
  taskflow-pro, devops-toolkit, shopease, fittrack, devtools-cli, portfolio-v1,
  neural-playground — all `published`, `sort_order` 1–11.

`description`, `hue_from`/`hue_to`, `icon_key`, and `content` are placeholders —
refine via admin CRUD (`PUT /api/v1/admin/projects/{id}`).

---

## 8. Service Relations

```
                    ┌─────────────────────────────────────────┐
                    │           project-service :5296          │
                    │  public reads · admin CRUD · demo engine  │
                    └───────┬───────────────────────┬──────────┘
              outbox poll   │                       │ JWT (JWKS)
        (every 5s, consumer │                       │ validation
         "activity-service")│                       ▼
                            ▼                 ┌─────────────┐
              ┌─────────────────────┐         │ auth-service│
              │  activity-service   │         │  :5000      │
              │  feed + classifier  │         └─────────────┘
              └─────────────────────┘
                            │
              project.* events → writing/project_* activity rows

  ImageKit (external) ◄── media uploads (screenshots, demo assets)
  Demo backends (external https) ◄── proxy_chat queries (SSRF-guarded)
```

- **auth-service** — JWT issuer; project-service validates tokens via JWKS. No direct calls.
- **activity-service** — sole outbox consumer today; polls `/api/v1/outbox/pending` as
  `activity-service` and classifies `project.*` events into the user feed.
- **notification-service / ai-studio** — registered as allowed outbox consumers (keys accepted);
  no pollers configured yet.
- **record-service / blog-service** — separate content domains (community record entries vs.
  admin showcase projects); intentionally not unified.

---

## 9. Local Development

```powershell
cd services\project-service

# restore + build
dotnet restore ProjectService.slnx
dotnet build ProjectService.slnx

# apply migrations (creates project schema + seed data)
dotnet ef database update --project ProjectService.Infrastructure --startup-project ProjectService.API

# run (reads ProjectService.API/.env)
cd ProjectService.API
dotnet run
```

Smoke checks:

```powershell
curl http://localhost:5296/api/v1/health
curl "http://localhost:5296/api/v1/projects?limit=6"
curl http://localhost:5296/api/v1/projects/ai-weather-rag
curl http://localhost:5296/api/v1/projects/categories
```

Admin endpoints require a JWT with `type=admin` or `role=Admin` from auth-service.

---

## 10. Project Tree

```
project-service/
├── ProjectService.slnx
├── Dockerfile                          # .NET 10, port 5296, healthcheck /api/v1/health
├── README.md
└── ProjectService.API/
    ├── .env / .env.example             # secrets (gitignored) / template
    ├── appsettings.json / appsettings.Development.json
    ├── Program.cs                      # ApiPilot + JWT(JWKS) + Resilience + DI + middleware
    ├── ProjectService.API.csproj       # ApiPilot.*, JwtBearer, EF.Design, Serilog, Swashbuckle
    ├── Adapters/ApiPilotCorrelationContext.cs
    ├── Controllers/
    │   ├── ProjectsController.cs           # public: list/detail/categories
    │   ├── AdminProjectsController.cs      # admin CRUD + lifecycle + versions + audit
    │   ├── AdminCategoriesController.cs    # admin category CRUD
    │   ├── DemoController.cs               # public demo session/query/close
    │   ├── MediaController.cs              # admin ImageKit media
    │   ├── OutboxController.cs             # inter-service outbox pending/ack/status
    │   ├── EventsController.cs             # inter-service inbound event ingest
    │   ├── HealthController.cs             # health/ping/dependencies/db/redis
    │   └── InterServiceAuth.cs             # per-consumer X-Api-Key resolution
    ├── DTOs/                              # ProjectUpsertRequestDto, CategoryUpsertRequestDto, DemoRequests
    ├── Middleware/                        # RateLimitingMiddleware, SecurityHeadersMiddleware
    └── Security/                          # AuthContextAccessor, AuthorizationHandlers, SecurityEventLogger
├── ProjectService.Application/
│   ├── Common/                            # DatabaseSettings, EventEnvelope
│   └── Interfaces/                        # service contracts + IAuthContext/IRateLimiter/messaging
├── ProjectService.Domain/
│   └── Entities/                          # Project, ProjectCategory, ProjectVersion,
│                                          # ProjectAuditLog, DemoSession, MediaAsset,
│                                          # OutboxMessage(+Consumer), InboxMessage
└── ProjectService.Infrastructure/
    ├── Persistence/
    │   ├── AppDbContext.cs                # schema "project", all DbSets
    │   ├── DatabaseConnectionManager.cs / DatabaseStartupVerifier.cs
    │   ├── Configurations/                # EF mappings + HasData seeds
    │   └── Migrations/                    # InitialCreate, SeedData
    ├── Services/                          # ProjectQueryService, ProjectAdminService,
    │                                      # CategoryService, DemoService, MediaService, ImageKitService
    ├── Outbox/OutboxEmitter.cs            # transactional outbox writer
    ├── Inbox/InboxProcessor.cs            # inbound dedup + dispatch
    ├── Events/EventHandlerRegistry.cs     # handler map (empty — reserved)
    ├── Resilience/ExecutionStrategyExtensions.cs
    ├── Caching/                           # Redis connection + startup verifier
    ├── Security/                          # RedisRateLimiter, HtmlContentSanitizer
    └── Logging/                           # structured sinks + scrubber
```

---

## 11. Event Style

All outbound events use the shared `EventEnvelope` (see `EventEnvelope.cs`):
`eventId`, `eventType`, `userId`, `userType` (`admin`), `priority`, `correlationId`,
`payload`, `timestamp`. Written to `project.outbox_messages` inside the business
transaction by `OutboxEmitter` (`broker='api'`, `source_service='project-service'`,
`delivery_guarantee='at_least_once'`).

| Event type | Emitted on | Activity classification |
|---|---|---|
| `project.created` | admin create | writing / project_created |
| `project.updated` | admin update (fields list in payload) | writing / project_updated |
| `project.deleted` | soft-delete → archived | writing / project_deleted |
| `project.published` | publish (+ version snapshot) | writing / project_published |
| `project.unpublished` | unpublish → draft | writing / project_unpublished |
| `project.archived` | archive | writing / project_archived |
| `project.restored` | version rollback | writing / project_restored |
| `project.media.uploaded` / `project.media.deleted` | media lifecycle | writing / media_* |

Consumers dedup on `eventId`; acks are per-consumer via `outbox_message_consumers`.
