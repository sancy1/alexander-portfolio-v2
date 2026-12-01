# Activity Service

**Activity Center** backend — aggregates events from every platform service into a
single per-user activity feed ("what happened across my accounts"). Consumes outbox
events from producer services, classifies them, projects them into `activity_events`,
and serves filtered/paginated feeds with stats, trends, and breakdowns.

- **Port:** `5293` (`ASPNETCORE_URLS`)
- **Stack:** .NET 10 / ASP.NET Core, EF Core 10 + Npgsql (PostgreSQL), ApiPilot 1.0.7,
  Portfolio.Resilience 0.9.0, JWT (JWKS RS256 + HS256 fallback), Redis (optional)
- **Schema:** `activity` (isolated; user references are logical UUIDs)

---

## 1. Feature Overview

### User surface (authenticated, own activity only)

| Feature | Endpoint | Description |
|---|---|---|
| Activity feed | `GET /api/v1/activity?limit=&cursor=` | Paginated feed of the caller's events, newest first. Cursor-based pagination. |
| Day groups | `GET /api/v1/activity/day-groups?limit=` | Feed grouped by day (Today / Yesterday / date) for UI section headers. |
| Stats | `GET /api/v1/activity/stats?period=week|month|…` | Aggregate counts per category/subtype over a period. |
| Trend | `GET /api/v1/activity/trend?period=` | Time-series counts for charts. |
| Breakdown | `GET /api/v1/activity/breakdown?period=` | Counts grouped by category for donut/bar charts. |

All endpoints are scoped to the authenticated user — no cross-user reads.

### Inter-service surface (outbound polling only)

Activity-service does **not** expose an outbox for others to poll; it is a pure
consumer. It polls each producer's outbox endpoint directly:

| Producer | Outbox path | Consumer identity | API key env |
|---|---|---|---|
| auth-service | `/api/outbox` | `activity-service` | `AUTH_SERVICE_API_KEY` |
| blog-service | `/api/v1/outbox` | `activity-service` | `BLOG_SERVICE_API_KEY` |
| record-service | `/api/v1/outbox` | `activity-service` | `RECORD_SERVICE_API_KEY` |
| project-service | `/api/v1/outbox` | `activity-service` | `PROJECT_SERVICE_API_KEY` |
| ai-studio | `/api/v1/outbox` | `activity-service` | `AI_STUDIO_API_KEY` |

Each producer must have `INTER_SERVICE_API_KEY_ACTIVITY` set to the same value as the
corresponding `*_SERVICE_API_KEY` here.

---

## 2. Architecture

```
ActivityService.API            ActivityController (feed/day-groups/stats/trend/breakdown),
│                              HealthController, JWT auth, ApiPilot middleware
├── Middleware/                RateLimitingMiddleware, SecurityHeadersMiddleware
├── Security/                  AuthContextAccessor, SecurityEventLogger
└── DTOs/

ActivityService.Application     Contracts: IActivityQueryService, IInboxProcessor,
│                               IActivityProjector, IAuthContext, IRateLimiter, …
└── Common/                     DatabaseSettings, EventEnvelope

ActivityService.Domain          Entities: InboxMessage, ActivityEvent, OutboxMessage(+Consumer)
└── (no dependencies)

ActivityService.Infrastructure
├── Persistence/               AppDbContext (schema "activity"), connection manager,
│   ├── Configurations/        EF mappings
│   └── Migrations/
├── Events/                    EventClassifier (static rule table:
│                              "source|eventType" → category/subtype/title/meta/target)
├── Inbox/                     InboxProcessor (dedup on event_id → dispatch)
├── Projector/                 ActivityProjector (inbox row → activity_events row)
├── Services/                  ActivityQueryService (feed/stats/trend/breakdown queries)
├── BackgroundServices/        SourceOutboxPollerJob (one per producer),
│                              ActivityRetentionJob (daily cleanup)
├── Resilience/                ExecuteInResilientTransactionAsync
├── Caching/                   Redis connection + startup verifier
├── Security/                  RedisRateLimiter
└── Logging/                   Structured sinks + SensitiveDataScrubber
```

### Ingestion pipeline

```
producer.outbox_messages
  ↑ SourceOutboxPollerJob (per producer, every ~5s)
    GET {producer}/api/v1/outbox/pending?consumer=activity-service  (X-Api-Key)
  → activity.inbox_messages  (dedup on event_id; retry_count on failure)
  → InboxProcessor → ActivityProjector
  → EventClassifier.Classify(sourceService, eventType)
      → category, subtype, title template, meta template, target
  → activity_events row (user_id, category, subtype, title, meta, target, occurred_at)
  → POST {producer}/api/v1/outbox/ack  (per-consumer ack)
```

### Classification

`EventClassifier` is a static dictionary keyed by `"{sourceService}|{eventType}"`.
Each rule maps to an `ActivityClassification`: category (`writing`, `ai`, `social`,
`system`, …), subtype, title template with `{field}` placeholders resolved from the
event payload, optional meta template, and target (deep-link) fields.

Adding a new producer event = adding one dictionary entry — no schema change.

### Retention

`ActivityRetentionJob` runs daily:
- deletes processed `inbox_messages` older than 7 days
- nulls `activity_events.payload` older than 90 days (keeps the row, drops the blob)
- deletes `activity_events` older than 180 days

---

## 3. Data Model

Schema `activity`.

| Table | Purpose | Key columns |
|---|---|---|
| `inbox_messages` | Inbound event staging | `event_id` (unique dedup), `event_type`, `source_service`, `payload` jsonb, `processed`, `retry_count`, `received_at` |
| `activity_events` | Projected feed rows | `user_id`, `category`, `subtype`, `title`, `meta`, `target` jsonb, `payload` jsonb (nulled after 90d), `occurred_at`, `created_at` |
| `outbox_messages` / `outbox_message_consumers` | Contract mirror (unused — activity-service produces no events) | — |

Indexes: `(user_id, occurred_at desc)` for feed pagination; `(user_id, category, occurred_at)`
for stats/breakdown.

---

## 4. Security Model

- **User scoping** — every query filters `user_id = IAuthContext.Current.UserId`;
  there is no admin cross-user read endpoint.
- **Rate limiting** — 120/min feed, 60/min stats/trend/breakdown/day-groups (per-user);
  60/min health (per-IP).
- **JWKS** — `JWKS_URL` must be HTTPS (http allowed only for localhost); keys auto-refresh
  on unknown `kid` (30s cooldown) — no restart on rotation.
- **Inter-service** — poller authenticates with per-producer `*_SERVICE_API_KEY`
  (`X-Api-Key` header); producers validate the same value as `INTER_SERVICE_API_KEY_ACTIVITY`.
- **Idempotency** — inbox dedup on `event_id` makes re-polls safe; acks are per-consumer.

---

## 5. Events Consumed

Classification rules live in `EventClassifier.cs`. Current producers:

| Source | Event types | Category |
|---|---|---|
| auth-service | `social.user.registered`, `social.user.logged_in`, `social.user.profile_updated`, `social.user.soft_deleted`, `social.user.permanently_deleted` | social / account_* |
| blog-service | `blog.post.published`, `blog.post.updated`, `blog.post.deleted`, `blog.comment.created`, `blog.media.*` | writing / post_*, comment_*, media_* |
| record-service | `record.profile.updated`, `record.entry.*`, `record.section.replaced`, `record.media.*` | writing / profile_*, entry_*, section_*, media_* |
| project-service | `project.created`, `project.updated`, `project.deleted`, `project.published`, `project.unpublished`, `project.archived`, `project.restored`, `project.media.*` | writing / project_*, media_* |
| ai-studio | `ai.generation.completed`, `ai.automation.completed`, `ai.automation.failed` | ai / ai_generation, ai_automation, ai_job_failed |

Unknown `(source, eventType)` pairs are logged and skipped — never crash the pipeline.

---

## 6. Configuration

See `ActivityService.API/.env.example`. Key variables:

| Variable | Purpose |
|---|---|
| `DATABASE_URL` | Neon Postgres (shared DB, `activity` schema) |
| `JWT_SECRET` / `JWKS_URL` / `JWT_ISSUER` / `JWT_AUDIENCE` | JWT validation |
| `AUTH_SERVICE_URL` / `BLOG_SERVICE_URL` / `RECORD_SERVICE_URL` / `PROJECT_SERVICE_URL` / `AI_STUDIO_URL` | Producer base URLs for outbox polling |
| `AUTH_SERVICE_API_KEY` / `BLOG_SERVICE_API_KEY` / `RECORD_SERVICE_API_KEY` / `PROJECT_SERVICE_API_KEY` / `AI_STUDIO_API_KEY` | Per-producer poller keys (must match each producer's `INTER_SERVICE_API_KEY_ACTIVITY`) |
| `REDIS_*` | Optional Redis (rate limiter + cache) |
| `ENABLE_SWAGGER` / `SWAGGER_ADMIN_*` | Gated Swagger + ApiPilot OpenAPI |
| `APIPILOT_FORCE_CSRF` | CSRF checks in Development |

---

## 7. Local Development

```powershell
cd services\activity-service
dotnet restore ActivityService.slnx
dotnet build ActivityService.slnx
dotnet ef database update --project ActivityService.Infrastructure --startup-project ActivityService.API
cd ActivityService.API
dotnet run
```

Smoke checks:

```powershell
curl http://localhost:5293/api/v1/health
curl http://localhost:5293/api/v1/health/ping
curl -H "Authorization: Bearer <jwt>" "http://localhost:5293/api/v1/activity?limit=20"
curl -H "Authorization: Bearer <jwt>" http://localhost:5293/api/v1/activity/stats?period=week
```

For end-to-end ingestion, run a producer (e.g. project-service) and trigger an event —
the poller picks it up within ~5s and it appears in the feed.

---

## 8. Service Relations

- **auth-service** — user events (`social.user.*`); also the JWT issuer.
- **blog-service / record-service / project-service / ai-studio** — event producers;
  activity-service polls their outboxes.
- **notification-service** — separate consumer of the same outboxes (notifications,
  not feed).
- No service consumes activity-service output — it is a terminal aggregator.
