# Record Service

Community **Record** — user-owned portfolio sections (projects, experience, education,
skills, etc.) rendered on public profile pages. Users manage their own record;
admins manage all records. Publishes `record.*` events to the activity feed.

- **Port:** `5295` (`ASPNETCORE_URLS`)
- **Stack:** .NET 10 / ASP.NET Core, EF Core 10 + Npgsql (PostgreSQL), ApiPilot 1.0.7,
  Portfolio.Resilience 0.9.0, JWT (JWKS RS256 + HS256 fallback), Redis (optional)
- **Schema:** `record` (isolated; auth references are logical UUIDs, no cross-schema FKs)

---

## 1. Feature Overview

### User surface (authenticated)

| Feature | Endpoint area | Description |
|---|---|---|
| My profile | `/api/v1/profiles/me` | View/update own public profile (display name, bio, avatar, links). |
| Public profile | `/api/v1/profiles/{username}` | Read another user's published record (respects visibility flags). |
| Entries CRUD | `/api/v1/entries` | Create/read/update/delete `PortfolioEntry` rows per section (`projects`, `experience`, `education`, `skills`, …). Section-specific fields live in the `extra` jsonb column. |
| Section replace | entries bulk endpoint | Atomically replace an entire section (used by the record editor). |
| Media | `/api/v1/record/me/media` | ImageKit uploads for resume files, certificates, project attachments (folder `record`). Magic-byte sniffing, 10 MB cap. |
| Studio | `/api/v1/studio/*` | AI-assisted record generation via ai-studio (generate → review → publish). Rate-limited per user. |

### Admin surface (`Admin` JWT role)

- Manage any member's record (same entry/profile endpoints with admin override).
- Health dependency checks (`/api/v1/health/dependencies|db|redis`).

### Inter-service surface (API-key auth, `X-Api-Key`)

| Endpoint | Purpose |
|---|---|
| `GET /api/v1/outbox/pending?consumer=` | Poll unprocessed outbox rows (consumers: `activity-service`, `notification-service`, `ai-studio`) |
| `POST /api/v1/outbox/ack` | Per-consumer ack of processed event ids |
| `GET /api/v1/outbox/status?consumer=` | Pending/processed counts |
| `POST /api/v1/events/inbound` | Inbound event ingest → `inbox_messages` → handler registry |

---

## 2. Architecture

```
RecordService.API            Controllers, JWT auth, ApiPilot middleware,
│                            rate limiting, security headers, inter-service auth
├── Controllers/             ProfilesController, EntriesController, MediaController,
│                            StudioController, OutboxController, EventsController,
│                            HealthController
├── Middleware/              RateLimitingMiddleware, SecurityHeadersMiddleware
├── Security/                AuthContextAccessor, AuthorizationHandlers
│                            (OwnerOnly / AdminOnly / UserOrAdmin), SecurityEventLogger
└── DTOs/

RecordService.Application     Contracts: IProfileService, IEntryService, IMemberSyncService,
│                             IAuthContext, IRateLimiter, IOutboxEmitter, IInboxProcessor,
│                             IEventHandler(Registry), IContentSanitizer, …
└── Common/                   DatabaseSettings, EventEnvelope

RecordService.Domain          Entities: RecordMember, PortfolioEntry, MediaAsset,
│                             OutboxMessage(+Consumer), InboxMessage
└── (no dependencies)

RecordService.Infrastructure
├── Persistence/             AppDbContext (schema "record"), connection manager,
│   ├── Configurations/      EF mappings
│   └── Migrations/
├── Services/                MemberSyncService, ProfileService, EntryService,
│                            MediaService, ImageKitService, StudioService,
│                            AuthProfileSyncService, BlogPostsService
├── Events/Handlers/         SocialUser* event handlers (auth → member projection)
├── BackgroundServices/      AuthInboxPollerJob (polls auth-service outbox)
├── Outbox/Inbox/            OutboxEmitter, InboxProcessor, EventHandlerRegistry
├── Resilience/              ExecuteInResilientTransactionAsync
├── Caching/                 Redis connection + startup verifier
├── Security/                RedisRateLimiter, HtmlContentSanitizer
└── Logging/                 Structured sinks + SensitiveDataScrubber
```

### Member sync (auth federation)

`AuthInboxPollerJob` polls auth-service's outbox every ~10s for
`social.user.*` events and stages them into `record.inbox_messages`.
Handlers (`SocialUserRegisteredHandler`, `SocialUserProfileUpdatedHandler`,
`SocialUserSoftDeletedHandler`, `SocialUserPermanentlyDeletedHandler`, …)
project auth users into `record_members` — the local member table that owns
entries. Member status (`active`/`suspended`/`deleted`) gates all writes.

---

## 3. Data Model

Schema `record`.

| Table | Purpose | Key columns |
|---|---|---|
| `record_members` | Local projection of auth users | `id` (= auth user id), `username`, `display_name`, `avatar_url`, `status`, profile fields |
| `portfolio_entries` | One content unit in a section | `member_id`, `section`, `title`, `description`, `url`, `slug`, `extra` jsonb, `sort_order`, `is_published` |
| `media_assets` | ImageKit asset metadata | `owner_id`, `file_name`, `content_type`, `file_size`, `imagekit_file_id`, `url`, `folder='record'`, `is_active`, `deleted_at` |
| `outbox_messages` / `outbox_message_consumers` | Transactional outbox + per-consumer ack | `event_id`, `event_type`, `payload` jsonb, `source_service='record-service'` |
| `inbox_messages` | Inbound event staging (dedup on `event_id`) | `event_type`, `source_service`, `payload` jsonb, `processed`, `retry_count` |

---

## 4. Security Model

- **Ownership** — `OwnerOnlyHandler` evaluates resource ownership server-side from
  route values (`userId`/`authorId`/`ownerId`) against `IAuthContext`; admins bypass.
- **Member status** — writes require an `active` `record_members` row (synced from auth).
- **Rate limiting** — per-user caps on entries/profiles/media; per-IP on public reads.
- **Uploads** — magic-byte content sniffing, 10 MB cap, filename sanitization, ImageKit folder isolation.
- **Sanitization** — `HtmlContentSanitizer` (allowlist) on user-supplied HTML/markdown fields.
- **Inter-service** — per-consumer `X-Api-Key` with fixed-time comparison.

---

## 5. Events

Outbound (`record.*`, `source_service='record-service'`):

| Event | Emitted on | Activity classification |
|---|---|---|
| `record.profile.updated` | profile change | writing / profile_updated |
| `record.entry.created` / `.updated` / `.deleted` | entry CRUD | writing / entry_* |
| `record.section.replaced` | bulk section save | writing / section_replaced |
| `record.media.uploaded` / `.deleted` | media lifecycle | writing / media_* |

Inbound (consumed from auth-service outbox): `social.user.registered`,
`social.user.logged_in`, `social.user.profile_updated`, `social.user.soft_deleted`,
`social.user.permanently_deleted` → member projection.

---

## 6. Configuration

See `RecordService.API/.env.example`. Key variables:

| Variable | Purpose |
|---|---|
| `DATABASE_URL` | Neon Postgres (shared DB, `record` schema) |
| `JWT_SECRET` / `JWKS_URL` / `JWT_ISSUER` / `JWT_AUDIENCE` | JWT validation |
| `INTER_SERVICE_API_KEY_<SVC>` | Per-consumer keys (incl. `INTER_SERVICE_API_KEY_PROJECT`) |
| `AUTH_SERVICE_URL` / `AUTH_OUTBOX_URL` / `AUTH_OUTBOX_ACK_URL` | Auth outbox polling |
| `AI_STUDIO_URL` | Studio generation backend |
| `BLOG_SERVICE_URL` | Author posts aggregation |
| `RISK_SERVICE_URL` | Abuse-report intake |
| `IMAGEKIT_PRIVATE_KEY` / `IMAGEKIT_FOLDER` | Media uploads (folder `record`) |
| `REDIS_*` | Optional Redis |
| `ENABLE_SWAGGER` / `SWAGGER_ADMIN_*` | Gated Swagger |

---

## 7. Local Development

```powershell
cd services\record-service
dotnet restore RecordService.slnx
dotnet build RecordService.slnx
dotnet ef database update --project RecordService.Infrastructure --startup-project RecordService.API
cd RecordService.API
dotnet run
```

Smoke checks: `curl http://localhost:5295/api/v1/health`,
`curl http://localhost:5295/api/v1/health/ping`,
`curl http://localhost:5295/openapi/v1.json` (when `ENABLE_SWAGGER=true`).

---

## 8. Service Relations

- **auth-service** — source of truth for users; record-service consumes `social.user.*`
  events to maintain `record_members`.
- **activity-service** — polls `record.*` outbox events into the user feed.
- **ai-studio** — Studio generation backend (`/api/v1/studio/*`).
- **blog-service** — author posts aggregated into the record's Blog tab.
- **risk-service** — abuse reports from public record actions.
- **project-service** — separate admin-curated showcase; intentionally not unified with
  community records.
