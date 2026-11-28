# 🏛️ Alexander Portfolio — System Architecture

> A plain-language deep dive for engineers onboarding to the platform.
> Covers the three services, how they talk to each other, and how events
> flow end-to-end. For setup commands see [`README.md`](./README.md); for
> the event payload contracts see [`shared/event-schemas/`](./shared/event-schemas/).

---

## 1. What this system is

Alexander Portfolio is a personal portfolio platform split into **three
independently deployable services** that share a PostgreSQL database and a
Redis cache. There is **no message broker** (no RabbitMQ/Kafka). Instead,
services communicate through a **transactional outbox + HTTP polling**
pattern, which gives at-least-once delivery with deduplication and no
infrastructure beyond Postgres.

The three services:

| Service | Language / Framework | Port | Responsibility |
| ------- | -------------------- | ---- | -------------- |
| **Auth Service** | C# / ASP.NET Core 10 | 5000 | Identity: JWT issuance, OAuth (Google/GitHub), admin & user account management, password operations, soft-delete/restore. |
| **Landing Page Service** | C# / ASP.NET Core 10 | 5287 | Public portfolio content (intro, projects, experience, blog), admin-gated content management, media uploads to ImageKit. |
| **Notification Service** | Go / Gin | 8081 | **The central hub / single source of truth** for notifications and events. Owns all notification state, the central event store, user preferences, devices, and delivery tracking. REST APIs, WebSocket real-time push, inbox deduplication, digests, and the **event consumer** that polls the other two services. |

Each service owns its own slice of the database schema and its own `.env`
configuration, but they share the same `JWT_SECRET`, `DATABASE_URL`,
`REDIS_*` credentials, and `INTER_SERVICE_API_KEY` so they can interoperate.

---

## 2. High-level architecture

```
                        ┌─────────────────────────────┐
                        │        Clients / Frontend    │
                        │   (browser, mobile, Postman) │
                        └──────────────┬──────────────┘
                                       │ HTTPS / JWT
        ┌──────────────────────────────┼──────────────────────────────┐
        │                              │                              │
        ▼                              ▼                              ▼
┌───────────────┐            ┌──────────────────┐            ┌────────────────────┐
│ Auth Service  │            │ Landing Page Svc │            │ Notification Svc  │
│   (.NET 10)   │            │    (.NET 10)     │            │     (Go / Gin)     │
│   :5000       │            │     :5287        │            │      :8081         │
│               │            │                  │            │                    │
│ • JWT + OAuth │            │ • Public content │            │ • REST notify APIs │
│ • Admin/User  │            │ • Admin content  │            │ • WebSocket push   │
│ • Outbox write│            │ • ImageKit media │            │ • Inbox dedupe     │
│ • /api/outbox │            │ • Outbox write   │            │ • Polls outboxes   │
└───────┬───────┘            └────────┬─────────┘            └─────────┬──────────┘
        │                             │                                │
        │  writes events              │  writes events                 │  polls + acks
        │  to outbox table            │  to outbox table               │  over HTTP
        ▼                             ▼                                ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                        PostgreSQL (Neon) — shared                            │
│                                                                             │
│   auth schema        landing schema          notification schema            │
│   • admins           • content tables        • notifications  ★ owned here  │
│   • social_users     • media_assets          • inbox_messages (dedupe)      │
│   • outbox_messages  • outbox_messages       • events (central store) ★      │
│   • outbox_consumers • outbox_consumers      • delivery tracking            │
│                                                                             │
│   Redis (Aiven): token blacklist, cache, rate-limit counters, idempotency   │
└─────────────────────────────────────────────────────────────────────────────┘
```

### The Notification Service is the single source of truth

Auth and Landing Page do **not** store notifications. They only *emit events*
into their own `outbox_messages` tables. The Notification Service is the
**only** service that owns notification state — it pulls events from every
producer, deduplicates them, stores them in its central `events` table, and
turns them into notifications. Clients read notifications **only** from the
Notification Service.

```
   Auth Service                Landing Page Service           Notification Service
   ┌────────────┐               ┌──────────────────┐            ┌────────────────────┐
   │ outbox_    │               │ outbox_          │            │  inbox_messages    │
   │ messages   │               │ messages         │            │  (dedupe)          │
   │ (pending)  │               │ (pending)        │            │                    │
   └─────┬──────┘               └────────┬─────────┘            │  events            │
         │                               │                      │  (central store) ★ │
         │  GET .../outbox/pending        │  GET .../outbox/pending│                    │
         │  (X-Api-Key)                  │  (X-Api-Key)          │  notifications ★   │
         │◄──────────────────────────────┼──────────────────────│  preferences ★     │
         │                               │                      │  devices ★         │
         │  POST .../outbox/ack          │  POST .../outbox/ack  │  delivery state ★  │
         │  (X-Api-Key)                  │  (X-Api-Key)          │                    │
         └───────────────────────────────┴─────────────────────►│  WebSocket push ──►│ Clients
                                                                └────────────────────┘
```

The Notification Service owns, in its own schema: `notifications`,
`inbox_messages` (dedupe), `events` (central event store), `preferences`,
`devices`, and delivery-tracking tables. No other service writes to these.

---

## 3. The event flow — the heart of the system

This is the most important thing to understand. Events (user registered,
profile updated, content published, etc.) are **not** pushed directly to the
notification service. They travel through a durable, poll-based pipeline.

### 3.1 The lifecycle of one event

```
  Producer (Auth or Landing)                Notification Service
  ─────────────────────────                ─────────────────────

  1. Business operation happens
     (e.g. admin registers, or
      a project is published)
            │
  2. In the SAME DB transaction,
     write the event row to the
     service's `outbox_messages` table
     (status = pending)
            │
            │         ┌──────────────────────────────────────┐
            │         │  Every 10 seconds, batch of 20:       │
            │         │  GET {service}/api/.../outbox/pending │
            │         │  Header: X-Api-Key: <shared secret>   │
            │         └──────────────────────────────────────┘
            │                              │
            │                              ▼
            │                    3. Fetch pending events
            │                       for consumer =
            │                       "notification-service"
            │                              │
            │                              ▼
            │                    4. For each event:
            │                       a. Insert into `inbox_messages`
            │                          with dedupe key → skip if seen
            │                       b. Store in central `events` table
            │                       c. Run EventProcessor → create
            │                          notification(s)
            │                       d. Deliver via WebSocket / store
            │                              │
            │                              ▼
            │                    5. POST {service}/api/.../outbox/ack
            │                       { messageIds: [...], consumer: "..." }
            │                       Header: X-Api-Key
            │                              │
            ▼                              ▼
  6. Producer marks the event as
     processed FOR THIS CONSUMER
     (per-consumer tracking table)
```

### 3.2 Why this design

- **No broker to operate.** Postgres is the queue. If the notification
  service is down, events simply accumulate in the outbox and are picked up
  when it recovers — nothing is lost.
- **Atomicity.** The event is written in the same transaction as the
  business change, so you can never have "the user was created but the
  event was lost" (or vice versa).
- **At-least-once + dedupe.** Polling may deliver an event more than once;
  the `inbox_messages` dedupe key makes processing idempotent.
- **Multi-consumer ready.** Each consumer (notification-service today,
  blog-service tomorrow) tracks its own progress in `outbox_consumers`, so
  adding a new consumer does not disturb existing ones.
- **Extensible.** Adding a new producer is a config entry in
  `cmd/api/main.go` (`services := []workers.ServiceConfig{...}`) — see the
  commented-out `blog-service` example there.

### 3.3 The two outbox endpoints (producer side)

Both Auth and Landing Page expose the same two inter-service endpoints,
both guarded by the `X-Api-Key` header (compared in constant time):

| Endpoint | Purpose |
| -------- | ------- |
| `GET .../outbox/pending?consumer=X&limit=N` | Returns unprocessed outbox rows for consumer `X`. A row is "pending" if it has not been globally processed AND has not been processed by `X` specifically. |
| `POST .../outbox/ack` | Body: `{ "messageIds": [...], "consumer": "X" }`. Marks those events as processed for consumer `X`. |

Path prefixes differ per service:

- **Auth Service** → `/api/outbox/...`
- **Landing Page Service** → `/api/v1/outbox/...`

The notification service knows which prefix to use via the `PathPrefix`
field in each `ServiceConfig`.

### 3.4 Event payload contract

Every event carries a consistent envelope. The canonical schemas live in
[`shared/event-schemas/`](./shared/event-schemas/) (e.g.
`user/user-registered.json`, `user/user-profile-updated.json`,
`admin/*`, `security/*`). A typical event looks like:

```json
{
  "eventId": "123e4567-e89b-12d3-a456-426614174000",
  "eventType": "user.registered",
  "routingKey": "user.registered",
  "sourceService": "auth-service",
  "userId": "...",
  "payload": { "...": "event-specific data" },
  "createdAt": "2026-11-28T14:00:00Z"
}
```

The notification service's `EventProcessor` reads `eventType` and `payload`
to decide what notification(s) to create and which channels (in-app,
WebSocket, email, etc.) to use.

---

## 4. Authentication & authorization boundaries

There are **three distinct trust boundaries**. Understanding which applies
to a given request is key.

### 4.1 End-user requests (JWT)

- Clients authenticate against **Auth Service** (`/api/v1/admins/login`,
  OAuth callbacks, etc.) and receive a **JWT** (HS256).
- The JWT is signed with the shared `JWT_SECRET` and carries
  `iss=auth-service`, `aud=portfolio-api`, plus role claims (`Admin`,
  `User`).
- Landing Page Service validates the same JWT (same secret/issuer/audience)
  for its admin-gated endpoints. It does **not** issue tokens — it only
  validates them.
- On logout, the token is blacklisted in Redis and rejected by middleware
  on subsequent requests.

### 4.2 Admin-only operations (role policy)

- Content mutations on Landing Page Service (create/update project,
  publish post, upload media, etc.) require a JWT **and** the `Admin` role,
  enforced via `[Authorize(Policy = "Admin")]`.
- Public read endpoints (intro, project listings, blog posts) require no
  auth.

### 4.3 Service-to-service requests (API key)

- The outbox endpoints are **machine-to-machine** — no JWT involved.
- The caller sends `X-Api-Key: <INTER_SERVICE_API_KEY>`. The server
  compares it against the configured key using
  `CryptographicOperations.FixedTimeEquals` (constant-time, no timing
  leak). If the key is not configured, every request is rejected.
- This key is shared across all three services and must match exactly in
  each `.env`.

### 4.4 Developer tooling (Swagger gating)

- Swagger UI is **off by default** and gated behind `ENABLE_SWAGGER=true`
  plus HTTP basic auth (`SWAGGER_ADMIN_USER` / `SWAGGER_ADMIN_PASSWORD`).
- There is no fallback credential — if the env vars are missing, Swagger
  is inaccessible.

---

## 5. Data stores

### 5.1 PostgreSQL (Neon) — system of record

Each service owns its schema/tables but they live in the same database:

- **Auth schema** — `admins`, `social_users`, `outbox_messages`,
  `outbox_consumers`.
- **Landing schema** — content tables (intro, projects, experience, blog),
  `media_assets`, `outbox_messages`, `outbox_consumers`.
- **Notification schema** — `notifications`, `inbox_messages` (dedupe),
  `events` (central event store), delivery-tracking tables.

The outbox tables are the integration backbone — they are ordinary tables,
not a separate queue.

### 5.2 Redis (Aiven) — cache & ephemeral state

- JWT token blacklist (revoked tokens).
- Rate-limiting counters (sliding window per IP on Landing Page).
- Idempotency keys and short-lived cache.
- Connection uses TLS with certificate validation enforced.

---

## 6. API surface at a glance

### Auth Service (`:5000`)

- Admin auth: register, login, logout, profile, change/reset password,
  account delete/restore.
- Social auth: Google/GitHub OAuth, complete registration, profile,
  avatar, account delete/restore.
- Admin social-user management: list, block/unblock, delete.
- Outbox admin: pending count, process, cleanup.
- Health: `/api/v1/health`, `/api/v1/health/ping`, `/api/v1/health/db`.

### Landing Page Service (`:5287`)

- Public content reads (no auth): intro, projects, experience, blog, media.
- Admin content writes (JWT + `Admin` role): create/update content, upload
  media to ImageKit.
- Inter-service outbox: `GET /api/v1/outbox/pending`,
  `POST /api/v1/outbox/ack` (X-Api-Key).
- Health endpoints (restricted).

### Notification Service (`:8081`)

- Notifications: list, unread count, get one, mark read/unread, archive.
- Preferences: get/update, mute/unmute service.
- Devices: register, list, unregister, last-active.
- WebSocket: `/ws` for real-time delivery, `/ws/metrics`.
- Events: query central event store (`/api/v1/events`).
- Outbox (consumer side): `/api/v1/outbox/pending`, `/ack`, `/status`.
- Admin analytics: daily, per-user, notification-type breakdown.
- Health: `/health`.

### Interactive docs

| Service | Swagger UI | OpenAPI spec |
| ------- | ---------- | ------------ |
| Auth | `http://localhost:5000/swagger` | `/swagger/v1/swagger.json` |
| Landing Page | `http://localhost:5287/swagger` (basic auth) | `/openapi/v1.json` (ApiPilot) |
| Notification | `http://localhost:8081/swagger/index.html` (basic auth) | `/swagger/doc.json` |

---

## 7. Cross-cutting concerns

- **Resilience** — outbound HTTP calls (notification-service, ImageKit)
  use named `HttpClient`s with retry/timeout policies via
  `Portfolio.Resilience`. Database access uses EF Core retry strategy.
- **Correlation** — ApiPilot correlation middleware assigns a request ID
  propagated through logs and error envelopes.
- **Error envelope** — ApiPilot standardizes error responses as
  `{ success, error: { code, message, fields }, meta: { requestId, ... } }`.
- **Rate limiting** — Landing Page applies a sliding-window per-IP limit.
- **CSRF / Origin policy** — ApiPilot origin policy validates browser
  origins; `AllowMissingOrigin=true` permits non-browser clients
  (Postman/curl/mobile) because JWT auth uses the `Authorization` header,
  not cookies, so there is no ambient-authority CSRF risk.
- **Background workers** (Notification Service) — outbox ingestors (one
  per producer), delivery-retry worker, auto-delete cleanup, hourly/daily
  digest workers.

---

## 8. Reading order for new engineers

1. This document (you are here).
2. `README.md` — setup, config, endpoint tables.
3. `shared/event-schemas/` — the event contracts.
4. `services/notification-service/internal/application/workers/` — the
   outbox ingestor (the consumer side of the event flow).
5. `services/landing-page-service/LandingPageService.API/Controllers/OutboxController.cs`
   — the producer-side outbox endpoints.
6. `services/auth-service/` — identity & JWT issuance.

> **Note:** `services/auth-service/README.md` contains a "Message Brokers"
> chapter describing RabbitMQ/Kafka that is **outdated** — the system now
> uses the outbox + HTTP polling model described above. Treat that chapter
> as historical.
