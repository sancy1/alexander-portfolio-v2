# Blog & AI Studio — Architecture Adaptation (Reality-Fitted)

**Status:** Evaluation approved, decisions pending
**Source design:** "Alexander Portfolio: Community Blog & AI Blog Studio — Merged Architecture, Security Design and Implementation Plan v2.1" (designer document, written without codebase context)
**Purpose:** This document adapts the v2.1 design to the actual codebase. All statements below were verified against the repository. Where the design conflicts with reality, this document wins.

---

## 1. Ground Truth — What Actually Exists

### 1.1 Services

| Service | Stack | Local port | DB schema | Outbox pattern |
|---|---|---|---|---|
| auth-service | .NET 10 (EF Core) | 5000 | `public` — PascalCase tables (`Admins`, `SocialUsers`, `OutboxMessages`) | **Single-consumer** — `ProcessedAt` only, endpoints at `/api/outbox/*` |
| landing-page-service | .NET 10 (EF Core + Npgsql) | 5287 | `landing_page` — snake_case tables | **Per-consumer** — `outbox_messages` + `outbox_message_consumers`, endpoints at `/api/v1/outbox/*` |
| notification-service | Go/Gin | 8081 | `notification` — snake_case tables | Central consumer — `GenericOutboxIngestorService` polls producers |

### 1.2 Verified mechanics

- **JWT**: HS256 symmetric, shared `JWT_SECRET` env var across all services. Issuer `auth-service`, audience `portfolio-api`. Claims: `NameIdentifier` (user Guid), `Name`, `Email`, `Role` (`Admin`/`User`), `type` (`admin`/`user`), `provider`. Hybrid extraction: HttpOnly `access_token` cookie first, `Authorization: Bearer` fallback.
  - .NET validation: `services/landing-page-service/LandingPageService.API/Program.cs` (JwtBearer setup)
  - Go validation: `services/notification-service/internal/security/jwt.go`
  - Token generation: `services/auth-service/AuthService.Infrastructure/Security/JwtGenerator.cs`
- **Inter-service auth**: single shared `INTER_SERVICE_API_KEY` env var, sent as `X-Api-Key` header, constant-time comparison, no fallback key. Implemented in `InterServiceOutboxController.cs` (auth) and `OutboxController.cs` (landing).
- **Outbox contract** (landing pattern — the correct fan-out pattern):
  - `GET {prefix}/outbox/pending?consumer=X&limit=N` → `{messages: [{id: eventId, eventType, routingKey, payload, createdAt}], count}`
  - `POST {prefix}/outbox/ack` body `{consumer, messageIds}` → per-consumer ack via `outbox_message_consumers` upsert
  - `GET {prefix}/outbox/status` → diagnostics
  - Path prefix differs: auth = `/api`, landing = `/api/v1`. The ingestor handles both via `ServiceConfig.PathPrefix`.
- **Notification ingestion**: `services/notification-service/internal/application/workers/generic_outbox_ingestor.go` — polls every 10s, dedups via `inbox_messages` (`InsertIfNotExists` on event id), processes, then acks. Adding a new producer = one `ServiceConfig` entry in `services/notification-service/cmd/api/main.go` (a commented `blog-service` example already exists at lines 144–150).
- **Event envelope**: camelCase JSON — `{eventId, eventType, userId, userType, priority, correlationId, payload}`. Auth sets outbox row `Id = envelope.EventId`; landing keeps row `Id` and `EventId` separate but returns `EventId` as the message `id`.
- **Landing stack to copy for Blog**: ApiPilot, Portfolio.Resilience (`AddPortfolioResilience` + named policies), EF Core + Npgsql with `DatabaseSettings`, StackExchange.Redis, ImageKit, `AddHostedService` background workers, raw SQL migrations in `migrations/` folder, integration tests via `WebApplicationFactory` + Testcontainers.
- **Deployment**: `docker-compose.yml` is ~90% commented out. Real deployment is `render.yaml` + managed Neon PostgreSQL + Aiven Redis. No local infra orchestration is authoritative.
- **Shared contracts**: `shared/event-schemas/` holds JSON schemas per domain (`user/`, `admin/`, `security/`, `common/`). New domains get `blog/` and `ai/` folders.
- **No Python exists in the repo.** No Python CI, Dockerfile, or deployment pattern. AI Studio introduces the first Python service.

### 1.3 Database topology

One shared PostgreSQL instance (Neon in production) hosting per-service schemas:

- auth → `public` schema, PascalCase tables, EF Core migrations (`AuthService.Infrastructure/Migrations/`)
- landing → `landing_page` schema, snake_case tables, raw SQL files (`services/landing-page-service/migrations/`)
- notification → `notification` schema, snake_case tables, Go migrations

One shared Aiven Redis instance; services namespace keys by prefix.

---

## 2. Evaluation Verdict

The v2.1 design is **architecturally sound and fits the codebase with 6 required adaptations**. The core decisions — three services, outbox + HTTP polling, no direct cross-service DB access, JWT-based auth, HS256 now / JWKS later — all match existing patterns. The designers' main blind spot was assuming greenfield infrastructure; in reality we extend three working services and one working event pipeline.

### Fits as-is (no changes needed)

- Transactional outbox + HTTP polling (no Kafka/RabbitMQ — notification already polls; Kafka/RabbitMQ config in notification-service is vestigial)
- Ports 5290 (Blog) / 5291 (AI Studio) — no conflicts with 5000/5287/8081
- JWT validation approach — Blog copies landing's `JwtBearer` block; AI uses PyJWT with same secret/issuer/audience
- M-06 event naming (`blog.*`, `ai.*` prefixes) — matches landing's `landing.*` convention
- M-07 HS256-now / JWKS-later migration path
- M-03/M-04 AI→Blog authenticated HTTP + idempotency keys
- ApiPilot + Portfolio.Resilience reuse for Blog (.NET)
- ImageKit for media (already used by landing)
- Redis key prefixes per service (§3.5 of design already correct)
- Notification Service extension = config entries + event-type handlers, not new infrastructure

---

## 3. Required Adaptations (design → reality)

### A1. M-02 "separate databases and credentials" → schemas on shared Neon

**Design says:** separate databases, separate credentials, no shared DB.
**Reality:** one Neon instance, per-service schemas, one `DATABASE_URL` per service env.

**Adaptation:** Blog, AI Studio, and Risk each get their own schema (`blog`, `ai_studio`, `risk`) on the shared Neon instance, each with its own PostgreSQL role/credential. This preserves logical isolation (no cross-schema queries, separate connection strings) at zero extra infrastructure cost. Physical database separation can happen later without code changes.

### A2. Auth outbox is single-consumer — upgrade required for Blog

**Problem:** auth-service `OutboxMessages` has only `ProcessedAt` — no per-consumer tracking (`InterServiceOutboxController.cs`, `OutboxRepository.cs`). If notification-service acks `user.registered`, Blog Service would never receive it. The design requires Blog to consume `user.registered`, `user.profile.updated`, `user.deleted` (§3.3).

**Options:**
- **(a) RECOMMENDED — Upgrade auth outbox to per-consumer tracking.** Copy landing's `outbox_message_consumers` pattern: one migration + controller/repository changes. Makes auth consistent with landing, enables fan-out to notification + blog + future consumers.
- **(b) Lazy hydration.** Blog creates `blog_members` stubs from JWT claims on first authenticated request and refreshes via Auth API. No event consumption. Simpler, but loses `user.deleted` propagation and profile-change sync.

**Decision needed before S01.** Recommendation: (a) — it is a small, well-precedented change and the design's member-sync requirements justify it.

### A3. Standardize new services on `/api/v1/outbox/*` (landing pattern)

New services (Blog, AI Studio, Risk) must implement:

- `GET /api/v1/outbox/pending?consumer={name}&limit=N` — per-consumer pending via consumer-tracking table
- `POST /api/v1/outbox/ack` — body `{consumer, messageIds}`
- `GET /api/v1/outbox/status` — diagnostics
- `X-Api-Key` header auth with constant-time comparison (copy `OutboxController.ValidateApiKey`)
- Message `id` in pending response = **event ID** (landing semantics), not row PK

Do **not** copy auth's `/api/outbox/*` (no v1) or its row-Id-as-message-Id conflation. The ingestor's `PathPrefix` already handles `/api/v1`.

### A4. Naming conventions

| Element | Convention | Examples |
|---|---|---|
| Schema | snake_case | `blog`, `ai_studio`, `risk` |
| Tables | snake_case | `posts`, `post_revisions`, `ai_jobs`, `risk_decisions` |
| Event types | `{domain}.{entity}.{verb}` | `blog.post.published`, `ai.generation.completed`, `abuse.decision.recorded` |
| Redis keys | `{service}:{domain}:{id}` | `blog:post:{id}`, `ai:job:{id}`, `risk:decision:{id}` |
| Consumer IDs | `{service-name}` | `notification-service`, `blog-service`, `ai-studio` |

Auth's PascalCase/public-schema style is legacy — do not propagate it.

### A5. Roles and author identity gaps in Auth

- Auth has only `Admin`/`User` roles + `type` claim (`admin`/`user`). The design's "Contributor" role does not exist.
- `SocialUsers` has `DisplayName` but no dedicated `username` field visible in the entity; author directory and post slugs need a stable username/handle.
- Auth's `AddPublicProfileFields` migration may already add profile fields — verify during S01.

**Decisions needed:**
1. Map Contributor → existing `User` role, or extend auth-service with a new role?
2. Does `blog_members.username` derive from `DisplayName`, or does auth need a username field?

### A6. Python service is net-new infrastructure

AI Studio requires everything that doesn't exist yet:

- Python project layout (FastAPI + SQLAlchemy + Alembic + Pydantic)
- New GitHub Actions workflow (ruff/black/mypy/pytest — mirror the dotnet/go workflow structure)
- Dockerfile (Python base image — no existing pattern)
- `render.yaml` service entry
- Env config pattern: `DATABASE_URL`-equivalent scoped to `ai_studio` schema, `JWT_SECRET`/`JWT_ISSUER`/`JWT_AUDIENCE` shared, `INTER_SERVICE_API_KEY` shared
- PyJWT validation replicating `jwt.go` semantics (HS256, iss/aud checks, exp required)

Risk service (.NET) is cheaper — copy the landing-page solution structure.

---

## 4. Latent Issues Found During Evaluation

1. **Landing `IsProcessed` flag is never set in production code** — only in tests. Pending queries effectively rely solely on `outbox_message_consumers`. New services should treat per-consumer tracking as the sole source of truth; the `IsProcessed` column can exist for schema parity but must not gate pending queries.
2. **Auth outbox `Id` = event ID** (via `OutboxHelper`: `Id = Guid.Parse(envelope.EventId)`), while landing keeps them separate. Both work because each service is internally consistent — but new services should follow the landing pattern (separate `id` PK + `event_id` column, return `event_id` as message `id`) for clarity.
3. **`docker-compose.yml` is mostly dead code** — don't add new services there expecting it to work; update `render.yaml` and document local dev via per-service `dotnet run` / `go run` / `uvicorn`.
4. **Notification ingestor acks duplicates too** — intentional (prevents reprocessing loops), but means a poison message that always fails *processing* (not ingestion) stays unacked and retries forever. Blog/AI event handlers must be idempotent and must not throw on already-processed events.
5. **45-sprint / ~90-week plan assumes one developer.** With two developers working parallel tracks (Blog vs AI), realistic elapsed time is roughly half, but the sprint *order* and dependencies in the plan remain valid.

---

## 5. Open Decisions (need answers before S01 contracts freeze)

| # | Decision | Recommendation |
|---|---|---|
| D1 | DB isolation: schemas on shared Neon vs separate databases | **Schemas** (`blog`, `ai_studio`, `risk`) + per-service DB roles |
| D2 | Auth outbox fan-out: upgrade to per-consumer vs lazy hydration | **Upgrade** (option A2a) |
| D3 | Contributor role: new auth role vs map to `User` | Map to `User` for MVP; add role later if needed |
| D4 | Author username source | Verify `AddPublicProfileFields` migration; derive slug from DisplayName if no username |
| D5 | Risk service port | **5292** |
| D6 | Inter-service auth: shared `INTER_SERVICE_API_KEY` vs per-pair keys (design M-08) | **Shared key for MVP** (consistent with existing 3 services); per-pair keys in hardening phase |
| D7 | Blog migrations: EF Core vs raw SQL | **EF Core migrations** (Blog is EF Core; auth precedent) |
| D8 | Timeline re-estimate | After S03, per plan's own instruction |

---

## 6. Adapted Target Architecture

```
┌─────────────────┐   ┌──────────────────┐   ┌─────────────────┐
│  auth-service   │   │ landing-page-svc │   │ notification-svc│
│  .NET 10 :5000  │   │  .NET 10 :5287   │   │   Go :8081      │
│  public schema  │   │ landing_page     │   │ notification    │
└────────┬────────┘   └────────┬─────────┘   └────────┬────────┘
         │ outbox /api        │ outbox /api/v1       │ polls all
         │                     │                       ▲
         ▼                     ▼                       │
┌─────────────────┐   ┌──────────────────┐            │
│  blog-service   │   │  ai-studio       │            │
│  .NET 10 :5290  │   │  Python :5291    │            │
│  blog schema    │   │  ai_studio       │            │
└────────┬────────┘   └────────┬─────────┘            │
         │ REST+JWT            │ REST+JWT              │
         ▼                     ▼                       │
┌─────────────────┐   ┌──────────────────┐            │
│  risk-service   │   │  (consumed by    │            │
│  .NET 10 :5292  │   │   blog + ai)     │            │
│  risk schema    │   └──────────────────┘            │
└─────────────────┘                                   │
         ▲                                             │
         └──────── outbox /api/v1 (all three) ─────────┘
```

**Event flow:** producers write outbox rows in the same DB transaction as domain changes → notification-service polls `/api/v1/outbox/pending?consumer=notification-service` → dedups via inbox → processes → acks. Blog and AI Studio emit `blog.*`/`ai.*`/`abuse.*` events the same way. Blog additionally consumes `user.*` events from auth (requires D2 upgrade).

**Shared infra:** one Neon PostgreSQL (schemas: `public`, `landing_page`, `notification`, `blog`, `ai_studio`, `risk`), one Aiven Redis (key prefixes per service), shared `JWT_SECRET`/`JWT_ISSUER`/`JWT_AUDIENCE`, shared `INTER_SERVICE_API_KEY` (MVP).

---

## 7. Sprint Plan Deltas vs v2.1

The 45-sprint structure and phase gates remain valid. Insert/adjust:

- **Before S01:** resolve D1–D6 (this document's decisions).
- **New sprint (suggest S02.5 or fold into S03):** "Auth outbox per-consumer upgrade" — migration + `InterServiceOutboxController` consumer param + repository changes + tests. Blocks Blog member-sync stories.
- **S01 contracts:** add `blog/` and `ai/` folders to `shared/event-schemas/`; define outbox envelope schema once (landing's `EventEnvelope` is the reference).
- **AI Studio track:** add Python CI workflow + Dockerfile + render.yaml entry as explicit early sprint tasks (not assumed to exist).
- **Risk service:** assign port 5292, copy landing solution layout.
- **Notification config:** S27-equivalent becomes "register `blog-service`, `ai-studio`, `risk-service` in `GenericOutboxIngestorService` services list + add event-type handlers" — smaller than designed since the mechanism exists.

---

## 8. Pre-S01 Checklist

- [ ] D1–D6 decisions recorded
- [ ] Auth outbox upgrade sprint scoped (if D2 = upgrade)
- [ ] `shared/event-schemas/blog/` and `shared/event-schemas/ai/` created
- [ ] Port assignments confirmed: Blog 5290, AI 5291, Risk 5292
- [ ] Python tooling decisions: uv vs pip+venv, SQLAlchemy vs SQLModel, Alembic confirmed
- [ ] render.yaml entries drafted for 3 new services
- [ ] No git push without explicit approval (standing rule)
