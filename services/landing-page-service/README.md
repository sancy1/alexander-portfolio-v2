# Landing Page Service

**Landing page CMS** — serves and administers the public marketing landing page:
configurable content sections, media, site config, and visitor analytics. Admin-only
writes; public reads. Emits `landing.*` events.

- **Port:** `5287` (`ASPNETCORE_URLS`)
- **Stack:** .NET 10 / ASP.NET Core, EF Core 10 + Npgsql (PostgreSQL), ApiPilot 1.0.7,
  Portfolio.Resilience 0.9.0, JWT (JWKS RS256 + HS256 fallback), Redis (optional)
- **Schema:** `landing` (isolated)

---

## 1. Feature Overview

### Public surface (anonymous)

| Feature | Endpoint area | Description |
|---|---|---|
| Content | content endpoints | Published landing-page content sections (hero, features, testimonials, CTA, footer, …). Only published rows are served. |
| Config | config endpoints | Public site config (theme, feature flags, contact links). |
| Analytics beacon | analytics endpoints | Visitor page-view/engagement beacons (rate-limited per IP). |

### Admin surface (`Admin` JWT role)

| Feature | Endpoint area | Description |
|---|---|---|
| Content CRUD | admin content | Create/edit/publish/unpublish/reorder sections; draft → published lifecycle. |
| Config | admin config | Update site config values. |
| Media | admin media | ImageKit uploads for landing assets (folder `landing`). |
| Analytics | admin analytics | Visitor analytics dashboards. |

### Inter-service surface (API-key auth, `X-Api-Key`)

| Endpoint | Purpose |
|---|---|
| `GET /api/v1/outbox/pending?consumer=` | Poll outbox (consumers: `activity-service`, `notification-service`) |
| `POST /api/v1/outbox/ack` | Per-consumer ack |
| `GET /api/v1/outbox/status?consumer=` | Pending/processed counts |
| `POST /api/v1/events/inbound` | Inbound event ingest → inbox → handler registry |

---

## 2. Architecture

```
LandingPageService.API        Controllers (public + admin), JWT auth, ApiPilot,
│                             rate limiting, security headers
├── Controllers/              ContentController, ConfigController, AnalyticsController,
│                             MediaController, AdminController, OutboxController,
│                             HealthController
├── Middleware/               RateLimitingMiddleware, SecurityHeadersMiddleware
├── Security/                 AuthContextAccessor, AuthorizationHandlers, SecurityEventLogger
└── DTOs/

LandingPageService.Application  Contracts: repositories, IOutboxEmitter, IInboxProcessor,
│                               IEventHandlerRegistry, IAuthContext, IRateLimiter, …
└── Common/                     DatabaseSettings, EventEnvelope

LandingPageService.Domain       Entities: content sections, media, config, analytics events,
│                               Outbox/Inbox
└── (no dependencies)

LandingPageService.Infrastructure
├── Persistence/               AppDbContext (schema "landing"), connection manager,
│   ├── Configurations/        EF mappings
│   └── Migrations/
├── Repositories/              IContentRepository, IMediaRepository, IConfigRepository,
│                              IAnalyticsRepository (+ EF implementations)
├── Services/                  ImageKitService, content/config/analytics services
├── BackgroundServices/        AuthInboxPollerJob (auth outbox → local projection)
├── Events/                    EventHandlerRegistry
├── Outbox/Inbox/              OutboxEmitter, InboxProcessor
├── Resilience/                ExecuteInResilientTransactionAsync
├── Caching/                   Redis connection + startup verifier
├── Security/                  RedisRateLimiter, HtmlContentSanitizer
└── Logging/                   Structured sinks + SensitiveDataScrubber
```

---

## 3. Data Model

Schema `landing`. Core tables:

| Table | Purpose |
|---|---|
| `content_sections` | Landing-page sections: `key`, `type`, `title`, `body` (sanitized), `payload` jsonb, `sort_order`, `status` (draft/published), `published_at` |
| `site_config` | Key-value site configuration (theme, flags, links) |
| `media_assets` | ImageKit metadata (folder `landing`) |
| `analytics_events` | Visitor page-view/engagement beacons |
| `outbox_messages` / `outbox_message_consumers` | Transactional outbox (`source_service='landing-page-service'`) |
| `inbox_messages` | Inbound event staging |

---

## 4. Security Model

- **Public reads** — only `published` content sections are served anonymously.
- **Admin writes** — `[Authorize(Policy = "Admin")]` on all admin endpoints.
- **Content sanitization** — `HtmlContentSanitizer` allowlist on section bodies.
- **Rate limiting** — per-IP on public reads + analytics beacons; per-user on admin.
- **Uploads** — magic-byte sniffing, 10 MB cap, ImageKit folder isolation.
- **Inter-service** — per-consumer `X-Api-Key` with fixed-time comparison.

---

## 5. Events

Outbound (`landing.*`, `source_service='landing-page-service'`):

| Event | Emitted on |
|---|---|
| `landing.content.published` / `.unpublished` | section lifecycle |
| `landing.config.updated` | site config change |
| `landing.media.uploaded` / `.deleted` | media lifecycle |

Inbound (from auth-service outbox): `social.user.*` → local projection (reserved).

---

## 6. Configuration

See `LandingPageService.API/.env.example`. Key variables:

| Variable | Purpose |
|---|---|
| `DATABASE_URL` | Neon Postgres (shared DB, `landing` schema) |
| `JWT_SECRET` / `JWKS_URL` / `JWT_ISSUER` / `JWT_AUDIENCE` | JWT validation |
| `INTER_SERVICE_API_KEY_<SVC>` | Per-consumer keys (incl. `INTER_SERVICE_API_KEY_PROJECT`) |
| `AUTH_SERVICE_URL` / `AUTH_OUTBOX_URL` / `AUTH_OUTBOX_ACK_URL` | Auth outbox polling |
| `NOTIFICATION_SERVICE_URL` | Notification dispatch (reserved) |
| `IMAGEKIT_PRIVATE_KEY` / `IMAGEKIT_FOLDER` | Media uploads (folder `landing`) |
| `REDIS_*` | Optional Redis |
| `ENABLE_SWAGGER` / `SWAGGER_ADMIN_*` | Gated Swagger |

---

## 7. Local Development

```powershell
cd services\landing-page-service
dotnet restore LandingPageService.slnx
dotnet build LandingPageService.slnx
dotnet ef database update --project LandingPageService.Infrastructure --startup-project LandingPageService.API
cd LandingPageService.API
dotnet run
```

Smoke checks: `curl http://localhost:5287/api/v1/health`,
`curl http://localhost:5287/api/v1/health/ping`,
`curl http://localhost:5287/openapi/v1.json` (when `ENABLE_SWAGGER=true`).

---

## 8. Service Relations

- **auth-service** — JWT issuer; landing-page-service consumes `social.user.*` events.
- **activity-service** — polls `landing.*` outbox events (when rules are added).
- **notification-service** — reserved for contact-form / announcement dispatch.
- **project-service / blog-service / record-service** — independent content domains.
