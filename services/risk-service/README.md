# Risk Service

**Abuse & risk engine** — receives abuse reports from public surfaces (record, blog,
landing, project), scores them, and emits risk decisions/events. Internal-only:
no public user endpoints beyond health; all writes are service-to-service.

- **Port:** `5292` (`ASPNETCORE_URLS`)
- **Stack:** .NET 10 / ASP.NET Core, EF Core 10 + Npgsql (PostgreSQL), ApiPilot 1.0.7,
  Portfolio.Resilience 0.9.0, JWT (JWKS RS256 + HS256 fallback), Redis (optional)
- **Schema:** `risk` (isolated)

---

## 1. Feature Overview

### Inter-service surface (API-key auth, `X-Api-Key`)

| Feature | Endpoint area | Description |
|---|---|---|
| Abuse reports | risk endpoints | Accept abuse reports from other services (public record/blog/project actions): reporter, target, reason, evidence payload. |
| Risk decisions | risk endpoints | Score/evaluate a subject (user, IP, content) → allow / review / block decision with reasons. |
| Outbox | `/api/v1/outbox/*` | Poll/ack outbox events (`risk.*`) for downstream consumers. |

### Health

| Endpoint | Description |
|---|---|
| `GET /api/v1/health` | Service status |
| `GET /api/v1/health/ping` | Liveness ping |

There is no anonymous public API — every functional endpoint requires a valid
inter-service API key or admin JWT.

---

## 2. Architecture

```
RiskService.API               RiskController (reports + decisions), OutboxController,
│                             HealthController, JWT auth, ApiPilot middleware
├── Middleware/               RateLimitingMiddleware, SecurityHeadersMiddleware
├── Security/                 AuthContextAccessor, InterServiceAuth, SecurityEventLogger
└── DTOs/

RiskService.Application        Contracts: IRiskDecisionService, IOutboxEmitter, IAuthContext, …
└── Common/                    DatabaseSettings, EventEnvelope

RiskService.Domain             Entities: AbuseReport, RiskDecision, OutboxMessage(+Consumer), InboxMessage
└── (no dependencies)

RiskService.Infrastructure
├── Persistence/              AppDbContext (schema "risk"), connection manager,
│   ├── Configurations/       EF mappings
│   └── Migrations/
├── Services/                 RiskDecisionService (scoring rules), report persistence
├── Outbox/Inbox/             OutboxEmitter, InboxProcessor
├── Resilience/               ExecuteInResilientTransactionAsync
├── Caching/                  Redis connection + startup verifier (decision cache)
├── Security/                 RedisRateLimiter
└── Logging/                  Structured sinks + SensitiveDataScrubber
```

### Decision flow

```
reporter service (record/blog/project/landing)
  → POST risk report (X-Api-Key, bound consumer identity)
  → AbuseReport persisted + RiskDecisionService.evaluate()
  → decision: allow | review | block (+ reasons, score)
  → risk.* outbox event (same transaction)
  → downstream consumers (activity/notification) react
```

---

## 3. Data Model

Schema `risk`.

| Table | Purpose | Key columns |
|---|---|---|
| `abuse_reports` | Incoming abuse reports | `reporter_service`, `reporter_id`, `target_type`, `target_id`, `reason`, `evidence` jsonb, `status` (open/reviewed/resolved/dismissed), `created_at` |
| `risk_decisions` | Scoring outcomes | `subject_type`, `subject_id`, `decision` (allow/review/block), `score`, `reasons` jsonb, `decided_at` |
| `outbox_messages` / `outbox_message_consumers` | Transactional outbox (`source_service='risk-service'`) | `event_id`, `event_type`, `payload` jsonb |
| `inbox_messages` | Inbound event staging (reserved) | `event_id`, `event_type`, `source_service`, `payload` jsonb |

---

## 4. Security Model

- **No anonymous surface** — functional endpoints require inter-service API key
  (`X-Api-Key`) or admin JWT.
- **Per-consumer keys** — `INTER_SERVICE_API_KEY_<SVC>` bound to caller identity
  (notification, auth, blog/risk, project, landing, ai-studio); fixed-time comparison.
- **Rate limiting** — per-consumer/IP on report intake to prevent report flooding.
- **Audit** — decisions and report state changes are persisted with timestamps;
  sensitive evidence is scrubbed by `SensitiveDataScrubber` in logs.

---

## 5. Events

Outbound (`risk.*`, `source_service='risk-service'`):

| Event | Emitted on |
|---|---|
| `risk.report.received` | new abuse report accepted |
| `risk.decision.made` | decision computed (allow/review/block) |
| `risk.report.resolved` | report closed |

Inbound: reserved (no active producers today).

---

## 6. Configuration

See `RiskService.API/.env.example`. Key variables:

| Variable | Purpose |
|---|---|
| `DATABASE_URL` | Neon Postgres (shared DB, `risk` schema) |
| `JWT_SECRET` / `JWKS_URL` / `JWT_ISSUER` / `JWT_AUDIENCE` | JWT validation (admin endpoints) |
| `INTER_SERVICE_API_KEY` | Legacy shared key |
| `INTER_SERVICE_API_KEY_<SVC>` | Per-consumer keys (reporters: record, blog, project, landing, …) |
| `REDIS_*` | Optional Redis (decision cache + rate limiting) |
| `ENABLE_SWAGGER` / `SWAGGER_ADMIN_*` | Gated Swagger |

---

## 7. Local Development

```powershell
cd services\risk-service
dotnet restore RiskService.slnx
dotnet build RiskService.slnx
dotnet ef database update --project RiskService.Infrastructure --startup-project RiskService.API
cd RiskService.API
dotnet run
```

Smoke checks: `curl http://localhost:5292/api/v1/health`,
`curl http://localhost:5292/api/v1/health/ping`.

---

## 8. Service Relations

- **record-service / blog-service / landing-page-service / project-service** —
  reporters of abuse from public actions (spam, abuse, illegal content).
- **activity-service / notification-service** — potential consumers of `risk.*`
  events (moderation alerts).
- **auth-service** — JWT issuer for admin endpoints.
