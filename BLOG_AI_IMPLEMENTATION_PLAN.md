# Blog & AI Studio — Implementation Plan (Reality-Adapted)

**Version:** 1.0 · 28 November 2026
**Source:** v2.1 merged design, adapted to the actual codebase per `BLOG_AI_ADAPTATION.md`
**Status:** Pending decisions D1–D8 (recommendations baked in; override before S01 freezes contracts)

---

## How to use this plan

- Build in sprint-number order; within a sprint, tasks in listed order. Do not start a sprint until every sprint under **Needs** meets its **Done when** line.
- If a sprint slips, move the rest forward and delay later sprints. Do not skip its tests.
- **Sequential build order (confirmed):** Blog Service (.NET 10) is built first through S10 — write, publish, read, and the `/internal/v1/*` endpoints AI needs. AI Studio (Python/FastAPI) follows from S11 onward; its sprints hard-depend on Blog endpoints existing. Risk Service (.NET 10) is small and may be built any time after S03, but its consumers (Blog S06-callers, AI S11) gate its real use.
- Phase 0 skeletons (S02/S03) may be created together since they contain no features — but no AI feature sprint starts before its Blog dependencies are Done.
- Every sprint delivers: migrations, updated OpenAPI, green CI, and a short demonstration.
- Frontend screens are out of scope; these sprints deliver the backend that serves them.
- Work package IDs: **B** = Blog, **A** = AI Studio, **R** = Abuse & Risk, **G** = release gate. Suffix `a`/`b` = first/second part.

---

## Platform facts (verified — do not re-derive)

| Fact | Value | Source |
|---|---|---|
| Auth service | .NET 10, port 5000, schema `public`, PascalCase tables | `services/auth-service` |
| Landing service | .NET 10, port 5287, schema `landing_page`, snake_case | `services/landing-page-service` |
| Notification service | Go/Gin, port 8081, schema `notification` | `services/notification-service` |
| New ports | Blog **5290**, AI Studio **5291**, Risk **5292** | D5 |
| New schemas | `blog`, `ai_studio`, `risk` on shared Neon, per-service DB roles | D1 |
| JWT | HS256, `JWT_SECRET`/`JWT_ISSUER`/`JWT_AUDIENCE`; claims `NameIdentifier`(Guid), `Name`, `Email`, `Role`(Admin/User), `type`(admin/user), `provider`; exp required | `JwtGenerator.cs`, `jwt.go` |
| Service auth (MVP) | shared `INTER_SERVICE_API_KEY`, `X-Api-Key` header, constant-time compare | `OutboxController.cs` |
| Outbox producer contract | `GET /api/v1/outbox/pending?consumer=X&limit=N`, `POST /api/v1/outbox/ack {consumer,messageIds}`, `GET /api/v1/outbox/status`; message `id` = event ID | landing `OutboxController.cs` |
| Outbox consumer registration | one `ServiceConfig` entry in `services/notification-service/cmd/api/main.go` | `generic_outbox_ingestor.go` |
| Blog stack to copy | ApiPilot, Portfolio.Resilience, EF Core+Npgsql, `DatabaseSettings`, StackExchange.Redis, ImageKit, `AddHostedService`, xUnit+Testcontainers | landing-page-service |
| AI stack | FastAPI, SQLAlchemy 2.x async, Alembic, asyncpg, LangGraph, PyJWT, httpx+tenacity+pybreaker, redis-py, structlog, ruff/black/mypy/pytest | v2.1 §4.3 |
| Deploy | `render.yaml` + Neon + Aiven Redis; `docker-compose.yml` is mostly dead code | repo root |
| Event schemas | `shared/event-schemas/{domain}/` JSON schemas | `shared/event-schemas/` |

**Naming conventions for all new code:** schemas `blog`/`ai_studio`/`risk`; tables snake_case; events `{domain}.{entity}.{verb}`; Redis keys `{service}:{domain}:{id}`; consumer IDs = service name.

---

## Phase 0: Foundations

### Sprint S00: Platform decisions and Auth outbox fan-out *(NEW — not in v2.1)*

**Needs:** nothing · **Work packages:** G0.1, B0.0, A0.0, R0.0

1. Record decisions D1–D8 in `BLOG_AI_ADAPTATION.md` §5 (recommendations: schemas on shared Neon; auth outbox upgrade; Contributor→User; shared API key MVP; EF Core migrations for Blog; Risk port 5292).
2. **Upgrade auth-service outbox to per-consumer tracking** (copy landing pattern):
   - EF migration: `OutboxMessageConsumers` table (`OutboxMessageId` FK, `ConsumerId`, `ProcessedAt`, `CreatedAt`, unique pair) in `public` schema.
   - Backfill: for every `OutboxMessages` row with `ProcessedAt != null`, insert consumer row `notification-service` (preserves current delivery state).
   - `InterServiceOutboxController.GetPending`: accept `consumer` query param; filter out messages already processed by that consumer.
   - `Acknowledge`: accept `consumer` field; upsert consumer rows instead of (only) setting message `ProcessedAt`. Keep setting message `ProcessedAt` when all known consumers are done, for cleanup compatibility.
   - `OutboxRepository`: add `GetPendingForConsumerAsync`, `MarkProcessedForConsumerAsync`.
   - Tests: two consumers each receive every event; ack by one does not hide from the other; duplicate ack idempotent.
3. Verify auth `AddPublicProfileFields` migration contents — does `SocialUsers` expose `username`/profile fields for `blog_members`? Record finding for S05.

**Test:** integration tests on auth outbox endpoints with two consumers.
**Done when:** notification-service still receives all events unchanged; a second consumer (`blog-service`) can poll and ack independently; decisions D1–D8 recorded.

### Sprint S01: Contracts before code

**Needs:** S00 · **Work packages:** B0.1, A0.1, R0.1

1. Approve section-1 merge decisions and v2.1 §16.1 baselines that affect schemas.
2. Write the **JWT claims spec using real claims**: `NameIdentifier` (user Guid = `auth_subject_id`), `Name`, `Email`, `Role` (`Admin`/`User`), `type` (`admin`/`user`), `provider`. Map design roles: Contributor → `User` (D3). Spec the swappable HS256→JWKS validator interface now, implement HS256 only.
3. Write the **service-auth spec for MVP**: shared `INTER_SERVICE_API_KEY` via `X-Api-Key`, constant-time compare (copy `FixedTimeEquals` from `InterServiceOutboxController.cs`). Per-pair credentials deferred to hardening phase (D6) — spec the interface so it can be swapped.
4. Write error envelope, pagination, correlation ID (`X-Correlation-Id` / `ICorrelationContext` pattern from landing), idempotency contracts — matching ApiPilot envelope `{ success, error: { code, message, fields }, meta }`.
5. Write outbox event envelope + JSON schemas in `shared/event-schemas/blog/`, `shared/event-schemas/ai/`, `shared/event-schemas/abuse/` — envelope shape = landing `EventEnvelope` (`eventId`, `eventType`, `userId`, `userType`, `priority`, `correlationId`, `payload`, camelCase).
6. Draft OpenAPI contracts: AI→Blog drafts (`POST /internal/v1/drafts`), content retrieval, media import, risk decision (`POST /api/v1/risk/decisions`).

**Test:** schema validation of every example payload.
**Done when:** contracts reviewed and committed; no open question blocks a database schema.

### Sprint S02: Blog Service skeleton

**Needs:** S01 · **Work packages:** B0.2, B0.3, B0.4

1. Create `services/blog-service/` solution by copying `landing-page-service` structure: `BlogService.API`, `BlogService.Application`, `BlogService.Domain`, `BlogService.Infrastructure`, `BlogService.Tests`, `BlogService.IntegrationTests`, `BlogService.sln`. Target `net10.0`.
2. Wire in Program.cs (copy landing's): `DATABASE_URL` env (fail-fast), `DatabaseSettings`, `AddDbContext` with `HasDefaultSchema("blog")`, `AddPortfolioResilience` (policies: `neon-database`, `notification-outbox`, `imagekit-api`, `risk-service`, `ai-studio`), ApiPilot, `AddAuthentication().AddJwtBearer` with the landing JWT block verbatim (`JWT_SECRET` ≥32 chars fail-fast, `JWT_ISSUER`, `JWT_AUDIENCE`, `ClockSkew.Zero`), `AddAuthorization` policies `Admin`/`User`.
3. Add `IOutboxEmitter`/`IInboxProcessor` equivalents, `AuthInboxPollerJob`-style hosted service (polls auth `/api/outbox/pending?consumer=blog-service` — works because S00 upgraded auth), Redis via `IRedisConnectionManager` pattern.
4. EF Core initial migration: `blog` schema, `outbox_messages` + `outbox_message_consumers` tables (landing DDL shape, snake_case), `__EFMigrationsHistory`.
5. `GET /health`, `GET /health/ready` (db + redis checks), Swagger + `/openapi/v1.json` via ApiPilot.
6. `.env.example` with: `DATABASE_URL` (blog role), `JWT_SECRET`, `JWT_ISSUER`, `JWT_AUDIENCE`, `INTER_SERVICE_API_KEY`, `REDIS_HOST/PORT/PASSWORD/DB`, `NOTIFICATION_SERVICE_URL`, `IMAGEKIT_*`, `PORT=5290`.
7. GitHub Actions `deploy-blog-service.yml` (copy landing workflow: dotnet setup, test, docker build/push); `render.yaml` service entry (port 5290).

**Test:** health 503 with DB down; envelope contract test; migration up/down; JWT valid/invalid/expired/wrong-audience.
**Done when:** fresh clone runs with one command, CI green, service reachable on :5290.

### Sprint S03: AI Studio and Risk skeletons

**Needs:** S01 · **Work packages:** A0.2, A0.3, A0.4, R0.2

**AI Studio (`services/ai-studio/`):**
1. Create Python project per v2.1 §8.1 layout: `app/{api/v1/routes,api/v1/dependencies,core,domain,application,agents,infrastructure,schemas}`, `workers/`, `migrations/`, `tests/`, `scripts/`. Package manager: **uv** (lockfile committed).
2. `pyproject.toml`: fastapi, sqlalchemy[asyncio] 2.x, alembic, asyncpg, pydantic 2 + pydantic-settings, pyjwt, httpx, tenacity, pybreaker, redis-py, structlog, opentelemetry, ruff/black/mypy, pytest+pytest-asyncio+testcontainers.
3. `app/core/jwt.py`: PyJWT HS256 validation mirroring `jwt.go` exactly — alg allowlist, iss/aud checks, **exp required**, `NameIdentifier`→user_id, `type`/`role`→user_type. Unit-test against tokens minted by auth-service.
4. `app/core/config.py`: pydantic-settings — `DATABASE_URL` (ai_studio role), `JWT_SECRET/ISSUER/AUDIENCE`, `INTER_SERVICE_API_KEY`, `REDIS_*`, `BLOG_SERVICE_URL=http://localhost:5290`, `RISK_SERVICE_URL=http://localhost:5292`, provider keys (empty defaults).
5. Alembic init with `ai_studio` schema; `ai_outbox_messages` + `ai_outbox_consumers` tables; `/api/v1/outbox/pending|ack|status` endpoints (same contract as landing).
6. `GET /health`, `GET /health/ready`; `/openapi/v1.json` (FastAPI default, configure path per M-20); structlog JSON logging; correlation middleware reading `X-Correlation-Id`.
7. `workers/` skeletons: generation, automation, usage_reconciliation, cleanup (empty loops).
8. Provider fakes in `app/infrastructure/providers/fake.py` so later tests never call paid models.
9. `Dockerfile` (python:3.13-slim, uv sync), `.github/workflows/deploy-ai-studio.yml` (ruff, black --check, mypy, pytest), `render.yaml` entry (port 5291).

**Risk Service (`services/risk-service/`):**
10. Copy landing solution structure → `RiskService.*` projects, net10.0, port **5292**, schema `risk`.
11. Same Program.cs wiring minus JWT (internal service — `X-Api-Key` only), `risk` schema migration with `risk_events`, `risk_decisions`, `risk_rules`, `suspensions` stub tables, `/health`, `/health/ready`, `/openapi/v1.json`, CI workflow, render.yaml entry.

**Test:** settings validation; migrations up/down; health with dependencies down; envelope matches Blog contract; JWT tests incl. missing-exp rejection.
**Done when:** all five services (auth, landing, notification, blog, ai, risk) start together locally and pass CI.

---

## Phase 1: Release 1 — write, publish and generate

### Sprint S04: Blog authentication and authorisation

**Needs:** S02 · **Work packages:** B1.1, B1.3, B1.4, B1.5

1. JWT bearer setup already wired in S02 — add `AuthContext` accessor: `userId` from `NameIdentifier`, `userType` from `type`/`Role` claims.
2. Reusable authorization handlers: `OwnerOnly`, `AdminOnly`, `UserOrAdmin`; ownership checks as EF query filters, never trust client-supplied author IDs.
3. Request size limits, security headers middleware, error redaction (never echo internals), per-IP + per-user fixed-window rate limiting via `Microsoft.AspNetCore.RateLimiting` + Redis counters (`blog:ratelimit:*` keys).
4. Security-event logging on denials and sensitive changes (structured, no PII beyond user id).

**Test:** valid/invalid/expired/wrong-audience/wrong-issuer tokens; cross-user access denied without data leakage.
**Done when:** every later endpoint is protected with one policy.

### Sprint S05: Outbox and member projection

**Needs:** S04 · **Work packages:** B8.1, B8.2, B1.2

1. `blog.outbox_messages` + `blog.outbox_consumers` tables (EF migration); `OutboxEmitter` copied from landing's `OutboxEmitter.cs` — broker `"api"`, source `"blog-service"`, `EventId` separate from row `Id`, envelope via shared `EventEnvelope` shape.
2. `OutboxController` at `/api/v1/outbox/{pending,ack,status}` — copy landing's controller: `X-Api-Key` + `FixedTimeEquals`, `consumer` param, per-consumer pending via `OutboxMessageConsumers`, ack upserts consumer rows. Cap `limit` ≤100.
3. `blog_members` table: `id`, `auth_subject_id` (unique, = `SocialUsers.Id` Guid), `username`, `display_name`, `bio`, `avatar_url`, `role`, `verified_status`, `account_status`, timestamps. **External reference, not FK** (v2.1 §5.4).
4. `AuthInboxPollerJob` equivalent: polls auth `/api/outbox/pending?consumer=blog-service&limit=20`, dedups via `blog.inbox_messages` (`InsertIfNotExists` on event id), processes `user.registered` → create member stub, `user.profile.updated` → update fields + clear `blog:author:{userId}:profile` Redis cache, `user.deleted` → soft-delete member + emit `blog.author.deleted`. Ack only after commit.
5. Resolve D4: check S00 finding on `SocialUsers` username; if absent, derive `username` slug from `DisplayName` (unique-ified) and record decision.

**Test:** rollback writes no event; duplicate delivery no effect; two consumers each get every event; registered auth user appears as blog member.
**Done when:** a registered Auth user appears as a Blog member end-to-end.

### Sprint S06: Risk decision API, first version

**Needs:** S03 · **Work packages:** R1.1, R1.2

1. `risk` schema migrations: `risk_events`, `risk_decisions`, `risk_rules`, `risk_profiles`, `risk_entities`, `suspensions`, `risk_audit_logs` (v2.1 §7.3 subset for v1).
2. `POST /api/v1/risk/decisions` — synchronous decision endpoint per v2.1 §7.1 contract (`{service, actorId, action, resourceId, ipAddress, apiKeyId, requestId, signals}` → `{decision, riskScore, reasonCodes, policyVersion, retryAfterSeconds}`). Decisions: `allow|throttle|challenge|quarantine|deny`.
3. `POST /api/v1/risk/events` — async event ingestion.
4. Auth: `X-Api-Key` service credential only (no JWT — internal service). Constant-time compare.
5. First rules engine: request-velocity and repeated-auth-failure counters (Redis `risk:` prefix + Postgres rules table).
6. **Fail-open/fail-closed table per action** — document in code + docs: public reads fail-open; costly generation, key creation, publish fail-closed.
7. Typed clients: Blog side = `RiskServiceClient` with Portfolio.Resilience policy `risk-service`; AI side = httpx+tenacity+pybreaker equivalent. Document the mapping.

**Test:** each decision type; outage behaviour per action; unauthorised caller rejected; contract test vs v2.1 §7.1 schema.
**Done when:** Blog and AI test clients receive allow and deny decisions.

### Sprint S07: Posts schema and draft CRUD

**Needs:** S04, S05 · **Work packages:** B2.1, B2.2

1. EF migration `blog` schema: `posts`, `categories`, `tags`, `post_categories`, `post_tags` with indexes (v2.1 §5.4 columns verbatim — `title(300)`, `slug` unique, `status`, `origin`, `deleted_at`, etc.).
2. `status`: `draft|scheduled|published|archived` + `deleted_at` (M-15). `origin`: `manual|ai_assisted|autonomous|imported` (M-15 note: generation modes are not origins).
3. Draft CRUD endpoints `POST/GET/PUT/DELETE /api/v1/blog/posts` — owner-only via S04 policies; soft delete sets `deleted_at`.
4. Legal status-transition state machine (domain service, unit-tested).
5. Emit `blog.post.created/updated/deleted` via outbox in same transaction.

**Test:** ownership on every op; constraints; transaction rollback; illegal transitions rejected.
**Done when:** signed-in user manages own drafts via API.

### Sprint S08: Content safety, slugs and versions

**Needs:** S07 · **Work packages:** B2.3, B2.4, B2.5

1. `Ganss.Xss` HtmlSanitizer on `body_html` save; extract `body_text` for search/previews.
2. Unique slug generation (title → slug, collision suffix); SEO fields, `word_count`, `read_time_minutes`.
3. `post_versions` table + snapshot on save; restore endpoint; optimistic concurrency (`xmin` or version column).

**Test:** XSS vectors (script, event handlers, javascript: URLs, mutation XSS); slug collisions; version restore; concurrent edit conflict.
**Done when:** hostile HTML neutralised; any earlier version restorable.

### Sprint S09: Publish and public reading

**Needs:** S08 · **Work packages:** B6.4, B3.1, B3.4

1. Publish/archive as one transaction + `blog.post.published` outbox event (payload per v2.1 §3.2: post_id, title, slug, author_id, category, tags).
2. `GET /api/v1/blog/posts` (public list: pagination, status=published only) and `GET /api/v1/blog/posts/{slug}` (article + author + TOC).
3. Drafts never visible publicly — query filters + integration test proving it.

**Test:** draft never public; stable pagination; event written once; scheduled posts not visible early.
**Done when:** create → publish → read end-to-end.

### Sprint S10: Blog endpoints for AI Studio

**Needs:** S06, S09 · **Work packages:** B9.1, B9.2

1. Service-auth handler for AI Studio: `X-Api-Key` (shared key MVP) + optional `X-Service-Name: ai-studio`; restricted to `/internal/v1/*` route group only.
2. `GET /internal/v1/content/{postId}` — published posts + requester's own permitted drafts (user_id param validated against member record).
3. `POST /internal/v1/drafts` — idempotent draft creation per v2.1 Appendix B payload (`job_id`, `user_id`, `origin`, `result`, `usage`, `scores`); derive idempotency key from `job_id`; sanitise HTML via S08 path; return `201 {post_id, status:"draft"}`.
4. `GET/DELETE /internal/v1/jobs/{id}` equivalents not needed here (AI owns jobs) — Blog exposes `GET /internal/v1/posts/{id}/status` for reconciliation.

**Test:** contract tests; repeated idempotency key → one post; other users' private drafts never returned; service credential rejected on public routes.
**Done when:** test client creates a draft exactly as AI Studio will.

### Sprint S11: AI identity, Blog client and safety baseline

**Needs:** S03, S06, S10 · **Work packages:** A1.1–A1.5

1. JWT dependency (`app/api/v1/dependencies/auth.py`): PyJWT validation from S03; require verified email for AI use (check `email_verified` claim or auth profile endpoint — verify claim availability in S01 spec).
2. `app/infrastructure/blog_client.py`: typed httpx client — base URL config, `X-Api-Key` + `X-Correlation-Id` headers, tenacity retry+jitter, pybreaker circuit breaker, timeout budgets. Map to Portfolio.Resilience behaviour; document mapping in `docs/`.
3. `app/infrastructure/risk_client.py`: same pattern → `POST /api/v1/risk/decisions` for generation + credential-change actions.
4. SSRF-safe URL checker stub (`app/core/ssrf.py`): scheme allowlist, private/loopback/link-local/metadata IP rejection, DNS-resolve-and-pin (full impl in S33).
5. Request limits (body size, timeout), secret redaction in structlog (`filter_secrets` processor — BYOK keys, JWTs, provider keys never logged).

**Test:** token failures; Blog/Risk outage behaviour (fail-closed for generation per S06 table); private-network targets rejected.
**Done when:** signed-in user reaches only their own AI resources.

### Sprint S12: Providers and model routing

**Needs:** S11 · **Work packages:** A2.1–A2.5

1. Provider interface (`app/domain/providers/base.py`): `generate()`, `stream()`, `count_tokens()`, `get_context_window()`, `get_usage()`, `validate_credentials()`, `get_model_capabilities()` (v2.1 §4.5).
2. Two real adapters (OpenAI-compatible + one other per D8-provider decision) + fake adapter.
3. `ai_models` catalogue table + seed: provider, model, role (primary/secondary/fallback/image/embedding), context window, capabilities, prices, enabled, quotas.
4. Routing: primary→secondary→fallback, per-model timeout/retry/concurrency, circuit breaker per provider; `provider_health_events` table.

**Test:** routing order; timeout; rate limit; malformed response; usage mapping; fallback triggers.
**Done when:** short completion works through either provider.

### Sprint S13: BYOK credentials

**Needs:** S12 · **Work packages:** A3.1, A3.2

1. Envelope encryption (`app/infrastructure/encryption.py`): AES-256-GCM, dedicated key hierarchy, `key_version`, master key from env secret for MVP (KMS later per M-18). Columns per v2.1 §8.2 (`ciphertext`, `nonce`, `auth_tag`, `key_fingerprint`).
2. Endpoints: `POST/GET /api/v1/ai/byok-keys` (masked list), `DELETE .../{id}`, `POST .../{id}/validate`, `POST .../{id}/rotate`. One active credential per user+provider.
3. Validation = minimal real provider call; failure → `BYOK_KEY_INVALID` with sanitised message.
4. Audit every change (`ai_audit` or reuse pattern); rotation purges old ciphertext after 24h (cleanup worker); user deletion immediate.
5. Log/trace scrubber test: scan captured logs for key material — must be zero hits.

**Test:** round-trip + tamper detection; masked listing; cross-user denied; no key in logs/prompts/traces.
**Done when:** user's key stored encrypted and used for a test call.

### Sprint S14: Usage ledger, allowance and limits

**Needs:** S13 · **Work packages:** A3.3–A3.6

1. `usage_ledger` append-only table (v2.1 §8.5 columns); one row per model call — never update.
2. `free_usage_balances` + atomic reservation: `INSERT ... ON CONFLICT` decrement inside the same transaction as job creation; Redis `ai:usage:{user}:{date}` as cache only — Postgres is authority.
3. Limits enforcement: daily/monthly tokens, daily jobs (default 3, admin-configurable), concurrent jobs, req/min, token/min, input/output/context size caps.
4. Endpoints: `GET /api/v1/ai/usage` (ledger summary), `GET /api/v1/ai/usage/context` (context-window vs allowance — the two-different-limits display per §8.5).
5. BYOK calls recorded with `usage_source=byok`, no platform charge; `free_tier` default.

**Test:** parallel requests cannot overspend (concurrency test); free vs BYOK recorded separately; limit-hit → `ai.usage.limit_reached` outbox event.
**Done when:** every call metered; limits enforced atomically.

### Sprint S15: Job model, worker and AI events

**Needs:** S14 · **Work packages:** A4.1, A4.2, A8.1

1. Tables: `ai_jobs`, `ai_job_steps`, `ai_job_events`, `ai_job_artifacts`, `agent_sessions` (v2.1 §8.2/§8.7 columns).
2. State machine: `queued→validating→retrieving_context→checking_duplicates→researching→outlining→drafting→quality_check→processing_images→seo_processing→final_duplicate_check→saving_to_blog→completed` + side states (`awaiting_user_input`, `awaiting_approval`, `retrying`, `cancel_requested`, `cancelled`, `failed`). Persist every transition.
3. `POST /api/v1/ai/generate` → validate + risk check + quota reserve + create job → `202 {job_id}`; idempotency_key dedup (same key → same job).
4. Separate worker process (`workers/generation`): PostgreSQL job claiming (`SELECT ... FOR UPDATE SKIP LOCKED`), safe retries, crash recovery — restart must not lose progress or repeat completed stages (checkpoints in `ai_job_steps`).
5. `ai_outbox_messages`/`ai_outbox_consumers` + emit `ai.job.created/started/completed/failed` etc. (v2.1 §3.2 list) via `/api/v1/outbox/*` endpoints from S03.

**Test:** legal transitions only; duplicate request → same job; two workers never claim one job; kill worker mid-job → resume without repeating completed steps.
**Done when:** dummy job runs queued→completed in worker.

### Sprint S16: Workflow graph and streaming

**Needs:** S15 · **Work packages:** A4.3–A4.6

1. LangGraph state + nodes skeleton (`app/agents/`): nodes as no-ops returning canned data; checkpoints per step.
2. `GET /api/v1/ai/jobs/{id}`, `POST .../cancel`, `POST .../retry`.
3. `GET /api/v1/ai/jobs/{id}/stream` — SSE per v2.1 §8.7 event types (`token`, `stage`, `tool_call`, `done`, `error`); persist `ai_job_events`; replayable feed (Redis Stream `ai:job:{id}:stream`, 1h TTL) so reconnect resumes.
4. Ownership check on stream endpoint (JWT user_id == job.user_id).

**Test:** kill worker mid-stream → reconnect resumes; cancel propagates; ownership enforced.
**Done when:** user watches job progress live and can cancel.

### Sprint S17: Context, prompts and outline

**Needs:** S16 · **Work packages:** A5.1, A5.6, A6.1, A6.2

1. Context assembly: fetch permitted Blog content via `blog_client` (published posts + user's own drafts); token-budget assembly with tiktoken estimates; truncation strategy documented.
2. `prompts` + `prompt_versions` tables; versioned templates with variables; render engine.
3. Topic-selection node (scratch mode) + outline node → `ai_job_artifacts` stores outline JSON.
4. `agent_sessions` context-window tracking (`context_window_limit/used`).

**Test:** token budgeting/truncation; prompt rendering; private content of others excluded; outline quality smoke.
**Done when:** a brief produces a sensible outline artifact.

### Sprint S18: Draft and hand off to Blog

**Needs:** S10, S17 · **Work packages:** A6.3, A6.7, A5.4a, A7.6a

1. Drafting node: full article generation with validated structure (headings, paragraphs, code blocks); stream tokens to job events.
2. Basic duplicate checks: exact title/slug match + normalised-text similarity against `content_embeddings`-free index (title/slug table scan for now; embeddings in S32).
3. Safety pass: output validation, untrusted-content handling (retrieved text never becomes instructions — delimiting + instruction hierarchy), injection test cases.
4. Hand-off: `blog_client.create_draft()` → `POST /internal/v1/drafts` with idempotency key = `job_id`; store `blog_post_id` on job; **reconciliation worker**: if job completed but post creation failed/lost, retry with same key — never create second post (v2.1 §9.1).
5. SEO fields: meta title/description, slug suggestion, tags from outline.

**Test:** brief→saved draft; Blog outage after generation → reconcile creates exactly one post; injection cases; duplicate title warning.
**Done when:** user generates an article and finds it as a Blog draft.

### Sprint S19: Observability, deployment and security check — Release 1 gate

**Needs:** S18 · **Work packages:** B8.4a, A8.3a, A8.6a, G1

1. OpenTelemetry traces across blog→ai→risk→provider→db→outbox carrying `X-Correlation-Id`; Serilog (Blog/Risk) + structlog (AI) JSON; metrics: latency p50/95/99, outbox backlog, job duration, tokens, cost, provider failures.
2. Deploy all services to staging via render.yaml — **schemas on shared Neon** (D1), separate DB roles; secrets per service in render env groups; rehearse backup/restore.
3. Security tests: authorisation matrix, secret-leak scan (logs/traces/errors), cost-abuse (quota bypass attempts), SSRF probes; fix all high-severity.
4. Runbooks: service recovery, outbox backlog, job stuck, provider outage, BYOK incident.

**Test:** end-to-end smoke in staging; restore rehearsal; trace shows full path.
**Done when:** Release 1 demonstrable in staging, zero open high-severity findings.

---

## Phase 2: Release 2 — community

### Sprint S20: Search, filters and trending

**Needs:** S19 · **Work packages:** B3.2, B3.3

1. PostgreSQL full-text search (`tsvector` on `body_text`/`title`) + `pg_trgm` fuzzy; filters: category, tag, date range; sorts: latest, trending (recency-weighted score per v2.1 §15.2 — replaces likes+comments×3), most-read.
2. `GET /api/v1/blog/posts?search=&category=&tag=&sort=&page=` — ApiPilot pagination envelope.

**Test:** filter combinations; ranking sanity; `EXPLAIN` on search queries (indexes from S07/S20 migration).
**Done when:** articles page fully served by API.

### Sprint S21: Related posts, authors and newsletter

**Needs:** S20 · **Work packages:** B3.5–B3.7

1. Related posts: same category/tag overlap + recency; `GET /api/v1/blog/posts/{slug}/related`.
2. Author profiles: `GET /api/v1/blog/authors/{username}`, directory `GET /api/v1/blog/authors` (top by follower count), `GET /api/v1/blog/authors/{username}/posts`.
3. Hero slides + home statistics endpoints (`GET /api/v1/blog/home`).
4. `newsletter_subscribers` table + `POST /api/v1/blog/newsletter/subscribe` — double opt-in via Notification Service email (confirmed-email only per v2.1 §15.2).

**Test:** recommendation excludes own drafts/deleted; unconfirmed email receives nothing.
**Done when:** blog home page fully served by API.

### Sprint S22: Reactions, bookmarks and follows

**Needs:** S19 · **Work packages:** B4.1–B4.3

1. `post_reactions` + `comment_reactions` tables — separate tables per v2.1 §5.4 correction; types `like|dislike|love|helpful|not_helpful`; mutual exclusivity via partial unique indexes (`like`↔`dislike`, `helpful`↔`not_helpful`); one row per user+target+type.
2. Atomic counter updates (`UPDATE ... SET likes = likes + 1` style or recomputed triggers — pick one, test concurrency).
3. `bookmarks`, `follows` — composite PK (user_id, target_id), DB constraints prevent dupes.
4. Events: `blog.reaction.created`, `blog.post.bookmarked`, `blog.author.followed` via outbox.

**Test:** reaction swap (like→dislike); duplicate prevention; 50-concurrent counter test.
**Done when:** engagement works; each action emits its event.

### Sprint S23: Comments

**Needs:** S22 · **Work packages:** B4.4

1. `comments` table (v2.1 §5.4: `parent_id` threading, `likes`, `pinned`, `deleted_at`); sanitise `body_html` via S08 path.
2. Endpoints: list (nested or flat+client-thread — pick flat with `parent_id`, document), create, edit own, delete own/mod, pin (mod+), like via `comment_reactions`.
3. Sorting (top/newest), pagination, comment search (`tsvector`).
4. Events: `blog.comment.created/replied`, `blog.comment.reported` (report endpoint stub → S24).

**Test:** thread depth; counts; hostile HTML; deleted comment rendering.
**Done when:** threaded conversation works end-to-end.

### Sprint S24: Moderation, sharing and spam rules

**Needs:** S23 · **Work packages:** B4.5, B4.6, R2.1

1. `content_reports`, `moderation_actions`, `blocked_users` tables; report endpoint (post/comment/user); mod queue `GET /api/v1/blog/moderation/queue`; actions: remove, restore, warn, suspend (suspend → `blog.user.suspended` event + member `account_status`).
2. `shares` table + `POST /api/v1/blog/posts/{id}/share` with platform param; share counts on post.
3. Risk Service rules (R2.1): comment frequency per user, n-gram similarity spam detection on comments; `review_cases` table; decisions feed back `throttle|quarantine`.
4. Mod permissions: `Role=Admin` or `moderator` flag on member (add `is_moderator` column — record decision).

**Test:** mod permission matrix; spam burst → quarantine; mass-reaction attempt → risk event.
**Done when:** abusive content reportable, reviewable, removable.

### Sprint S25: Collections and reading history

**Needs:** S24 · **Work packages:** B5.1, B5.2

1. Dashboard lists: `GET /api/v1/me/blog-dashboard/{saved,liked,shared,comments,posts,drafts,following,followers}` — all paginated, all owner-scoped.
2. `reading_history` (composite PK user+post, `progress` 0-100, `read_at`); `POST /api/v1/blog/posts/{id}/progress`.
3. Reading streak calculation (timezone-aware — store UTC, compute per-user TZ offset if provided).

**Test:** streak edge cases (DST, midnight boundary, timezone); dashboard lists match source records.
**Done when:** each dashboard list matches underlying records.

### Sprint S26: Overview, analytics, achievements and settings

**Needs:** S25 · **Work packages:** B5.3, B5.4a, B5.5, B5.6

1. `GET /api/v1/me/blog-dashboard/overview` — DB aggregates (counts, recent activity timeline); `post_stats_daily` table + `GET /api/v1/me/blog-dashboard/analytics` (views, reads, engagement, followers growth, traffic sources, category/post performance).
2. `achievements` + `user_achievements` tables; seed set (first post, 10 followers, 100 reads...); evaluation on relevant events.
3. `user_blog_settings` table (local presentation prefs only — notification prefs stay in Notification Service per v2.1 §5.4 note).
4. Privacy controls: user can hide own analytics.

**Test:** seeded data → totals match; performance on 10k posts; achievement triggers once.
**Done when:** dashboard fully served by API.

### Sprint S27: Notifications and Release 2 gate

**Needs:** S26 · **Work packages:** B8.3, A8.2, G2

1. **Notification Service registration**: add `ServiceConfig` entries in `services/notification-service/cmd/api/main.go` services list:
   - `{Name:"blog-service", URL: env BLOG_SERVICE_URL default http://localhost:5290, PathPrefix:"/api/v1"}`
   - `{Name:"ai-studio", URL: env AI_STUDIO_URL default http://localhost:5291, PathPrefix:"/api/v1"}`
   - `{Name:"risk-service", URL: env RISK_SERVICE_URL default http://localhost:5292, PathPrefix:"/api/v1"}`
   - Env bindings in `config.go` (`BLOG_SERVICE_URL`, `AI_STUDIO_URL`, `RISK_SERVICE_URL`) + `.env.example`.
2. Notification event-type handlers: register `blog.*`, `ai.*`, `abuse.*` event names in the event processor/router so they produce notifications (comment reply, post published, job complete, suspension, etc.).
3. Blog dashboard activity feed: `GET /api/v1/me/blog-dashboard/activity` — merges blog events + notification-service feed via its API.
4. AI usage proxy endpoint for dashboard (`GET /api/v1/me/blog-dashboard/ai-usage` → calls AI `/api/v1/ai/usage` with user JWT forwarded or service call — pick service call with user_id, document).
5. Community smoke + abuse + load tests in staging.

**Test:** publish post → notification-service ingests `blog.post.published` → notification delivered; duplicate delivery no double-notify; AI job complete → `ai.job.completed` flows.
**Done when:** Release 2 passes staging.

---

## Phase 3: Release 3 — developer access

### Sprint S28: Key generation and scopes

**Needs:** S27 · **Work packages:** B7.1, B7.2

1. Tables: `api_keys`, `api_key_scopes`, `api_key_usage_daily`, `api_key_audit_logs`, `api_key_ip_rules`, `idempotency_records` (v2.1 §5.4/§6).
2. Key format `bp_{env}_{public_key_id}_{secret}` (M-12); secret ≥32 bytes CSPRNG; store `public_key_id` + `key_hash` = HMAC-SHA-256(secret, server pepper) (M-13 — keyed hash, NOT Argon2id); full key shown once.
3. `POST /api/v1/me/api-keys` (JWT-only — key management never via API key per v2.1 §6.4 open item, default JWT until decided); scopes per §6.2 (`posts:read/create/update/delete/publish/schedule`, `comments:*`, `media:*`, `analytics:read`, `profile:read`); default `posts:read`.
4. `X-API-Key` auth handler for `/api/v1/external/*`: parse → lookup by `public_key_id` → HMAC verify → check status/expiry/scopes → set `ApiKeyContext`.
5. Personal key never gains admin privileges even if owner is admin (§6.2 rule — enforce in handler).

**Test:** format; hash verify; scope escalation denied; cross-user key use denied; admin-owner key still scoped.
**Done when:** key authenticates, limited to scopes.

### Sprint S29: Lifecycle and external CRUD

**Needs:** S28 · **Work packages:** B7.3, B7.4

1. Lifecycle: `expires_at` (max 365 days), rotation (new key + overlap window or immediate revoke), revocation + `revocation_reason`, suspension flag, per-account key-count limit.
2. `api_key_ip_rules` optional CIDR allowlist.
3. Audit: every create/rotate/revoke/suspend/use → `api_key_audit_logs` (ip, user_agent, metadata).
4. External endpoints `/api/v1/external/*` — full surface per v2.1 §6.4: `posts` (CRUD, publish, schedule), `comments`, `media` (upload/list), `categories`, `tags`, `analytics`, `profile`. Versioned, idempotency-key required on all writes, ApiPilot pagination; map scopes→operations (`posts:read` covers embedding own published posts on external sites; public feed of all authors uses the anonymous public endpoints — no key needed).
5. `idempotency_records` table: key+user+route → stored response, 24h TTL (Redis cache + PG authority).

**Test:** create→use→rotate→old rejected; replay returns stored response; expired/revoked rejected immediately.
**Done when:** external script creates and edits its own draft.

### Sprint S30: Rate limits and abuse response

**Needs:** S29 · **Work packages:** B7.5, B7.6, R3.1

1. Limit tiers (§6.3): free 60/min+1000/day, standard 300/min+10000/day, trusted 1000/min+100000/day — admin-assignable `rate_limit_tier` on key.
2. Limit dimensions: global, per-IP, per-user (across ALL user's keys — account quota), per-key, per-route, expensive-op, concurrency, upload-size. Redis sliding-window counters `blog:ratelimit:*`.
3. 429 responses: consistent envelope + `Retry-After` + limit headers.
4. Escalation → Risk Service: 10 rate-limit hits/5min → suspend key 15min; 50/hour → 24h + admin alert; repeated 401/403 → progressive lockout; unusual IP/volume/delete-publish patterns → risk evaluation → suspension + owner notification (via Notification Service).
5. CORS restriction on `/api/v1/external/*`.

**Test:** multi-key quota bypass attempt; suspension + recovery; 429 contract.
**Done when:** abusive traffic throttled and auto-suspended.

### Sprint S31: Penetration test and Release 3 gate

**Needs:** S30 · **Work packages:** B7.7, G3

1. Security suite: key brute-force (per-IP 401 limiting), replay, leaked-key simulation, scope escalation, timing attacks on hash compare (verify constant-time), enumeration.
2. External API guide (`docs/`): auth, scopes, limits, idempotency, error codes, examples; OpenAPI published.
3. Load test key traffic (k6/NBomber script in `tests/load/`).

**Test:** full security suite green; findings fixed or risk-accepted with sign-off.
**Done when:** Release 3 passes staging, no open high-severity.

---

## Phase 4: Release 4 — AI productivity

### Sprint S32: Content index and semantic duplicates

**Needs:** S31 · **Work packages:** A5.2, A5.3, A5.4b

1. `pgvector` extension + `content_embeddings` table (embedding vector, post_id, model, created_at); embedding adapter via provider interface.
2. AI Studio consumes `blog.post.published/updated/deleted` events — **register `ai-studio` consumer**: AI polls Blog's `/api/v1/outbox/pending?consumer=ai-studio` (Blog outbox already per-consumer from S05) OR Blog pushes? — **decision: AI polls Blog outbox** (consistent with notification pattern; no new push infra). Reconciliation job for missed events (periodic full re-index diff).
3. Duplicate detection upgrade: embedding cosine similarity + n-gram + topic/angle vs published posts; run before generation AND before hand-off (v2.1 §8.9); result = review signal stored on job, warning surfaced in response.

**Test:** lost/duplicate event handling; similarity threshold tuning; near-duplicate topic → warning.
**Done when:** near-duplicate topics raise warning.

### Sprint S33: Research and citations

**Needs:** S32 · **Work packages:** A5.5

1. `web_fetch`/`web_search` tools in `app/agents/tools/`: **full SSRF guard** (v2.1 §10.3 — scheme allowlist, DNS resolve + pin connected IP, redirect revalidation ≤3, size/time limits, no credential forwarding, isolated fetch+parse).
2. Source records: url, title, retrieved_at, claim_type (`verified_fact|sourced|model_explanation|user_claim|unverified`); citation rendering in draft; unsupported-claim flagging.
3. Research depth config per generation mode.

**Test:** redirect-to-private-IP; DNS rebinding; oversized page; invented-citation check (model must not fabricate — validator rejects unknown source IDs).
**Done when:** drafts show sources; no invented references.

### Sprint S34: Editor assistant and prompt library

**Needs:** S32 · **Work packages:** A6.4, A6.8

1. Assistant actions (v2.1 §8.10 list): improve section, conclusion, code example, engaging, related topics, shorten 20%, grammar/tone, meta description, expand, simplify, technical example, verify claims, suggest citations, FAQs, headings, notes, rewrite-for-audience, compare versions, social summary, newsletter excerpt. Each returns **diff/proposal — never silent overwrite**.
2. `POST /api/v1/ai/assist` — takes post content + action → returns proposed change; Blog applies on user accept (Blog endpoint `POST /api/v1/blog/posts/{id}/revisions/apply` or client-side — pick client-side diff apply, document).
3. Prompt library: `prompts`, `prompt_versions` (rollback), visibility (private/shared/platform), favourites/tags/categories, variables, examples, ratings, `uses_count`, community submission → moderation queue (reuse Blog mod or AI-side `safety_status` + injection scan on submit).

**Test:** each action returns valid diff; document never overwritten; prompt injection in community prompt blocked.
**Done when:** editor assist + prompt library work.

### Sprint S35: Scoring, SEO, settings and style learning

**Needs:** S34 · **Work packages:** A6.5, A6.6, A6.9, A6.10

1. `content_scores` table + scoring node: overall, SEO, readability, engagement, structure (0-100 each); feedback endpoint; internal-link suggestions (via content index).
2. `user_ai_settings` + `generation_rules` tables + endpoints: primary/secondary/fallback/image models, duplicate_prevention, internal_linking, auto_publish (default OFF), require_image, continuous_learning, budgets, retention, fallback policy, preferred model, per-model availability.
3. Style learning: `user_style_profiles` — compare AI draft vs published final version; opt-out + reset endpoints; no sensitive source retention; document "not model training".
4. BYOK rule: never fall back to platform-funded model unless user opted in (enforce in routing).

**Test:** score ranges; opt-out removes learning; BYOK no-platform-fallback enforced.
**Done when:** settings change generation behaviour end-to-end.

### Sprint S36: Blog media and import

**Needs:** S31 · **Work packages:** B6.1, B6.2, X-14

1. `media_assets` + `post_media` tables in `blog` schema (v2.1 §5.4); upload endpoint: type/size/content validation (magic bytes, not just extension), ImageKit storage (copy landing's ImageKit client + resilience policy), thumbnails.
2. `POST /internal/v1/media/import` — AI Studio sends file → Blog validates, stores to ImageKit, returns `media_id` (the only way AI images enter posts — v2.1 §8.11).
3. Post import: paste text, file upload (.md/.html/.txt), URL import (SSRF guard — reuse pattern, Blog-side implementation).
4. Media library endpoints: list, delete own, attach to post (`cover_media_id`, `post_media`).

**Test:** malicious file (polyglot, oversized, wrong MIME); SSRF on URL import; AI import round-trip.
**Done when:** posts have Blog-owned images; AI can import media.

### Sprint S37: AI images and Release 4 gate

**Needs:** S33, S35, S36 · **Work packages:** A7.1, A7.2, G4

1. Image strategy per job config (`image_mode: ask|library|generate`): library match via media_assets search → generate via image-capable provider → temp storage → user select → `POST /internal/v1/media/import` → `cover_media_id`/`post_media` on draft.
2. Image usage metering (`usage_ledger` image allowance counters).
3. Release 4 smoke + security tests in staging.

**Test:** import→draft attachment; provider/storage failure recovery; image cost metering.
**Done when:** Release 4 passes staging.

---

## Phase 5: Release 5 — automation and voice

### Sprint S38: Scheduled publishing

**Needs:** S31 · **Work packages:** B6.3, B6.5

1. `scheduled_publications` table; `POST /api/v1/blog/posts/{id}/schedule` (status→scheduled, `scheduled_at`), reschedule, cancel.
2. Blog publishing worker (`AddHostedService`): poll due schedules (`FOR UPDATE SKIP LOCKED`), publish in transaction + outbox event; retry with backoff; recovery on restart; **exactly-once** via status transition guard.
3. `blog.post.scheduled` event on schedule; publish emits `blog.post.published` at due time.

**Test:** private until due; worker restart mid-batch; double-claim impossible; cancel before due.
**Done when:** scheduled post publishes exactly once.

### Sprint S39: AI automation plans

**Needs:** S37, S38 · **Work packages:** A7.5–A7.7

1. `automation_plans` + `automation_runs` tables: RRULE recurrence (python-dateutil/rrule lib per M-19), config snapshot, next_run_at, status, review-or-autopublish policy.
2. Automation worker (`workers/automation`): claim due plans → risk+quota check → create generation job → on completion, Blog draft (or schedule if auto_publish explicitly enabled — Blog enforces policy at schedule time, AI never publishes directly).
3. Queue states, failure recovery (retry policy per plan), cancellation, audit trail.
4. `ai.automation.started/completed/failed` events.

**Test:** mock clock; duplicate trigger; Blog outage mid-run → recovery; auto-publish off by default enforced.
**Done when:** plan produces draft on schedule.

### Sprint S40: Voice-to-post

**Needs:** S37 · **Work packages:** A7.3, A7.4

1. `POST /api/v1/ai/transcribe` — audio upload ≤25MB/≤10min, format validation; transcription via provider adapter (Whisper/Deepgram per D8); optional filler removal; `voice_sessions` table (transcript, language, speaker detection, confidence, retention).
2. Short audio → `{transcript, structured_html}` direct; long → job with streaming.
3. Transcript edit endpoint → structure into draft (headings/paragraphs/code blocks) → hand off via S18 path.
4. Metering: transcription allowance in usage ledger; retention settings honoured.

**Test:** oversized/interrupted upload; retention deletion; transcript→draft flow.
**Done when:** speech becomes editable Blog draft.

### Sprint S41: Automation release gate

**Needs:** S39, S40 · **Work packages:** G5

1. Failure/recovery/cost-runaway tests: provider outage during automation, runaway loop detection (max jobs/day enforcement), queue backlog.
2. Runbooks + user docs for automation/voice.

**Test:** full automation smoke in staging.
**Done when:** Release 5 passes staging.

---

## Phase 6: Release 6 — maturity and launch

### Sprint S42: Analytics, risk intelligence and admin

**Needs:** S41 · **Work packages:** B5.4b, A8.3b, B8.4b, R4.1, X-16

1. Writer analytics deep-dive: traffic sources, audience, category/post performance (`post_stats_daily` rollups + `analytics_events` aggregation worker).
2. Admin views: AI usage/cost per user, error rates, model health (`provider_health_events` dashboard data), Blog admin stats.
3. Risk intelligence: behaviour anomaly rules (baseline vs current), `security_incidents`, `review_cases` workflow, cross-service correlation (join risk_events + blog/ai audit by request_id).
4. **Asymmetric JWT migration (M-07/X-16)**: auth-service signs RS256/ES256, publishes JWKS endpoint; landing/blog (.NET `JwtBearer` `ConfigurationManager` JWKS) + AI (PyJWT `PyJWKClient`) verify; HS256 fallback during transition; token revocation via existing Redis blacklist; migration test across all four services; then remove shared-secret validation.

**Test:** anomaly thresholds; JWKS migration — old HS256 tokens expire naturally, new tokens verify via JWKS on all services.
**Done when:** operators see platform health; JWT asymmetric live.

### Sprint S43: Load, security and recovery

**Needs:** S42 · **Work packages:** B8.5, A8.4, A8.5, G6.1

1. Load test (k6/NBomber): 100 concurrent users — p95 <200ms reads, <5s generation start (v2.1 §12 targets); tune indexes/limits/pools.
2. OWASP ASVS Level 2 checklist; pentest API keys + BYOK (exfiltration, log leakage); log audit for secrets/PII.
3. Recovery rehearsal: DB restore, worker crash, provider outage, outbox backlog drain.

**Test:** targets met; findings closed.
**Done when:** targets met, findings closed.

### Sprint S44: Beta

**Needs:** S43 · **Work packages:** B10.1, A8.6b

1. Feature flags (config-based per service) for internal users; feedback collection; bug triage.
2. Production smoke test.

**Done when:** no open launch blocker.

### Sprint S45: Public launch

**Needs:** S44 · **Work packages:** B10.2, G6.2

1. SLAs, on-call, dashboards, runbooks published; open access.
2. v2.1 §16.2 definition-of-done checklist verified.

**Done when:** completion list met.

---

## Testing & quality gates (adapted)

| Category | Implementation |
|---|---|
| Unit | .NET: xUnit+FluentAssertions (<5s suite); Python: pytest — rules, validators, state machines |
| Integration | .NET: WebApplicationFactory + Testcontainers (Postgres+Redis) — copy `LandingPageService.IntegrationTests`; Python: pytest-asyncio + testcontainers |
| Contract | Schema tests for every inter-service call (Blog↔AI, →Risk, →Auth, outbox envelope) — JSON schemas in `shared/event-schemas/` |
| Security | AuthZ matrix, secret-leak scans, abuse cases per sprint |
| Failure | Dependency outage per fail-open/closed table; worker kill/restart |
| Performance | k6/NBomber scripts in `tests/load/` per service |

**Targets (v2.1 §12):** >80% unit coverage per service; ≥1 success + 1 error test per endpoint; p95 <200ms reads, <5s generation start @100 concurrent.

## Deployment (adapted)

- **Compute:** render.yaml — 5 new services (blog:5290, ai:5291, risk:5292) + existing 3. AI API and workers deploy as separate render services (v2.1 X-15).
- **Data:** one Neon project — schemas `public`, `landing_page`, `notification`, `blog`, `ai_studio`, `risk`; DB roles `blog_service`, `ai_service`, `risk_service` with schema-scoped grants (D1).
- **Cache:** one Aiven Redis — key prefixes `blog:*`, `ai:*`, `risk:*` (v2.1 §3.5).
- **Secrets:** per-service env groups in render; `JWT_*` shared; `INTER_SERVICE_API_KEY` shared MVP (D6).
- **CI:** `deploy-blog-service.yml` (dotnet, copy landing), `deploy-ai-studio.yml` (uv+ruff+black+mypy+pytest+docker), `deploy-risk-service.yml` (dotnet); notification-service workflow unchanged (Go).

## API documentation (adapted)

- **Blog/Risk (.NET):** Swagger UI + ApiPilot `/openapi/v1.json` — copy landing setup.
- **AI (Python):** FastAPI `/docs` + `/redoc` + `/openapi/v1.json` (path per M-20); same envelope `{success, error:{code,message,fields}, meta}` via Pydantic models.
- **Docs folders:** `services/blog-service/docs/`, `services/ai-studio/docs/`, `services/risk-service/docs/` per v2.1 §14 structure; shared platform docs in `shared/event-schemas/` + root `ARCHITECTURE.md` update at S27.

## Open decisions carried forward

From v2.1 §16.1 still undecided: deleted-user post policy (soft-delete vs reassign — recommend soft-delete + `[deleted]` author); API-key→key-management endpoints (default: JWT-only); free allowance figures; first providers/speech service; team size/timeline re-estimate after S03.
From adaptation doc: D1–D8 confirmations.

**Standing rule: no git push without explicit approval.**
