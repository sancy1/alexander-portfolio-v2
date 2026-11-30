# Activity Center — Architecture Design & Implementation Plan

> Status: **IMPLEMENTED — Phases 0–2 done, gap-closure pass done (2026-11-30)**
> Prototype reference: `docs/new tasks/activity.md` (Lovable mock — UI/UX source of truth)
> Last updated: 2026-11-30

---

## 1. What Exists Today (audit of current state)

| Capability | Where | Verdict |
|---|---|---|
| Event production (outbox) | Every .NET service emits `EventEnvelope` to its own `outbox_messages` table inside the business transaction | ✅ Solid foundation — every service already has a "fingerprint" |
| Event consumption (inbox) | `notification-service` (Go) polls auth/blog/record outboxes, dedups via `inbox_messages`, fans out via `outbox_message_consumers` | ✅ Proven pattern — record-service already does this for auth (`AuthInboxPollerJob`) |
| Notification feed | `notification-service` → `notifications` table, routed by `event_routing_config`, respects mutes/quiet-hours/rate-limits | ⚠️ Wrong semantics for activity — see §2 |
| Notification action audit | `notification_user_actions_log` (Go repo) | ❌ Only tracks actions ON notifications (read/archive), not user activity |
| Blog dashboard activity | `DashboardController.Activity()` — ad-hoc merge of `AnalyticsEvents` + own `Comments` | ⚠️ Blog-only, not a real activity store |
| User-facing activity page | None | ❌ Does not exist |

**Conclusion:** No activity feed exists. Nothing to extend — this is a greenfield projection over events that are already being emitted.

---

## 2. Key Architectural Decision: New `activity-service` (not extending notification-service)

### Why NOT fold into notification-service

| Concern | Notifications | Activity |
|---|---|---|
| Direction | Events **ABOUT** you (others' actions on your content) | Events **BY** you (your actions) |
| Filtering | Routing config + user mutes + quiet hours + rate limits | **None** — record everything, always |
| Mutability | Read/unread/archive/delete — mutable rows | Immutable append-only timeline |
| Retention | 30–90 days (notification lifecycle) | Long-lived (profile history, stats, gamification) |
| Write volume | Low (only routed events) | High (every event incl. reads, edits, AI calls) |
| Failure impact | Missed notification = minor | Missed activity = timeline gap, stats drift |

Forcing activity through notification's routing/mute pipeline would **silently drop events** the user muted — exactly wrong for a personal timeline. Separate service = separate failure domain, separate scaling, separate retention.

### Why NOT fold into record-service

record-service owns community-record data (profile, portfolio entries, media). Activity is a **cross-service projection** — it must consume auth + blog + record + ai-studio events. Putting it in record-service couples every service's event stream to the record DB and violates bounded context.

### Chosen: standalone `activity-service`

- **Stack:** .NET 10 ASP.NET Core — same template as record-service.
- **Libraries:** **ApiPilot** (correlation, CSRF, origin policy, exceptions, pagination, OpenAPI) + **Portfolio.Resilience** (resilient EF transactions) — per platform standard.
- **Data:** PostgreSQL, schema `activity`, EF Core + Npgsql.
- **Cache:** Redis optional (stats/trend caching), in-memory fallback.
- **Events:** inbox/outbox poller pattern (copy `AuthInboxPollerJob` approach, generalized to N source services).

---

## 3. Event → Activity Mapping (the "fingerprint" layer)

Every service already emits typed events. The activity-service classifies each `eventType` into:

```
activity_events(
  id, user_id,            -- actor (the person who DID the thing)
  category,               -- reading | writing | social | ai | system
  subtype,                -- e.g. post_published, comment_posted, entry_created, ai_draft
  title,                  -- pre-rendered headline ("Published "X"")
  meta,                   -- secondary line ("2.1K views · System Design")
  actor_id,               -- for social events: who performed it (usually = user_id)
  target_type,            -- post | comment | user | entry | draft | media
  target_id,              -- deep-link target
  target_label,           -- display name of target ("Modern React Patterns")
  source_service,         -- auth-service | blog-service | record-service | ai-studio
  source_event_id,        -- original envelope eventId (dedup key)
  payload,                -- raw jsonb for future re-rendering
  created_at
)
```

### Mapping table (v1 — extend as services add events)

| Source event | Category | Subtype | Title template | Target |
|---|---|---|---|---|
| `auth.social.user.registered` | system | account_created | "Joined the platform" | — |
| `auth.social.user.loggedin` | system | signed_in | "Signed in" | — |
| `auth.social.user.public_profile_updated` | system | profile_updated | "Updated public profile" | user |
| `auth.admin.*` / `auth.security.*` | system | per-type | lifecycle/security titles | — |
| `blog.post.published` | writing | post_published | `Published "{title}"` | post |
| `blog.post.created/updated/deleted/scheduled` | writing | post_* | draft lifecycle titles | post |
| `blog.post.reacted` (actor) | social | reacted | `Reacted to "{postTitle}"` | post |
| `blog.post.reaction` (author) | social | reaction_received | `Your post received a {type}` | post |
| `blog.post.bookmarked` | reading | saved | `Saved "{postTitle}"` | post |
| `blog.post.share` (actor) | social | shared | `Shared "{postTitle}"` | post |
| `blog.post.shared` (author) | social | share_received | `Your post was shared` | post |
| `blog.comment.posted` (actor) | social | comment_posted | `Replied on "{postTitle}"` | comment |
| `blog.comment.created` (author) | social | comment_received | `New comment on "{postTitle}"` | comment |
| `blog.user.follow` / `blog.user.followed` | social | following / new_follower | follow events | user |
| `record.profile.updated` | writing | profile_updated | `Updated community record` | user |
| `record.entry.created/updated/deleted` | writing | entry_* | `Added/updated/removed "{title}" in {section}` | entry |
| `record.section.replaced` | writing | section_replaced | `Rewrote {section} section` | — |
| `record.media.uploaded/deleted` | writing | media_* | `Uploaded/Deleted "{fileName}"` | media |
| `ai.generation.completed` | ai | ai_generation | `AI generated content` | draft |
| `ai.automation.completed/failed` | ai | ai_automation / ai_job_failed | automation titles | — |

**Actor vs recipient:** blog emits BOTH perspectives — actor events (`*.reacted`, `*.share`, `*.bookmarked`, `*.posted`, `*.follow`) carry `userId`=actor; recipient events (`*.reaction`, `*.shared`, `*.created`, `*.followed`) carry `userId`=recipient. Classifier maps each to the correct subtype.

**Rule:** unmapped event types are **stored anyway** with `category='system'`, `subtype='unmapped'` — never dropped. A mapping registry (DB table or code map) lets us re-classify later without re-ingesting.

**Read-aggregation (implemented):** `finished_reading` events collapse per user+target+UTC-day in the projector — first event wins, duplicates skipped.

### Read-telemetry caveat

`blog.post.viewed` / reading events are **high-volume**. Options:
- **v1:** ingest all, rely on retention partitioning.
- **v1.1 (recommended):** aggregate reads — collapse N views of same post/day into one `finished_reading` event with `meta.readCount`. Implement as a 5-min tumbling buffer in the projector.

---

## 4. Data Model

```sql
CREATE SCHEMA IF NOT EXISTS activity;

CREATE TABLE activity.activity_events (
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         uuid NOT NULL,
    category        varchar(20)  NOT NULL,           -- reading|writing|social|ai|system
    subtype         varchar(60)  NOT NULL,
    title           varchar(300) NOT NULL,
    meta            varchar(500),
    actor_id        uuid,
    target_type     varchar(30),
    target_id       varchar(100),
    target_label    varchar(300),
    source_service  varchar(50)  NOT NULL,
    source_event_id varchar(100) NOT NULL,           -- dedup
    payload         jsonb,
    created_at      timestamptz  NOT NULL DEFAULT now()
);

-- Dedup: one row per source event
CREATE UNIQUE INDEX ux_activity_source_event ON activity.activity_events(source_service, source_event_id);
-- Feed query
CREATE INDEX ix_activity_user_time ON activity.activity_events(user_id, created_at DESC);
-- Filter queries
CREATE INDEX ix_activity_user_cat  ON activity.activity_events(user_id, category, created_at DESC);
-- Stats/trend
CREATE INDEX ix_activity_user_day  ON activity.activity_events(user_id, created_at);

-- Ingest bookkeeping (same pattern as record-service inbox_messages)
CREATE TABLE activity.inbox_messages (
    id uuid PRIMARY KEY,
    source_service varchar(50) NOT NULL,
    event_id varchar(100) NOT NULL,
    event_type varchar(150) NOT NULL,
    payload jsonb NOT NULL,
    received_at timestamptz NOT NULL DEFAULT now(),
    processed_at timestamptz,
    attempts int NOT NULL DEFAULT 0,
    last_error text,
    UNIQUE (source_service, event_id)
);

-- Consumer cursor per source service — NOT IMPLEMENTED (as-built):
-- per-consumer ack lives on the producer side (outbox_message_consumers /
-- ai_outbox_consumers), which is strictly better than a local cursor.
-- CREATE TABLE activity.consumer_cursors (...);  -- dropped from design
```

**Retention:** monthly range partitions on `created_at`; hot retention 180 days, cold archive optional. Partitioning added in Phase 4 (not needed for v1 volume).

---

## 5. Ingestion Pipeline

```
auth-service outbox ──┐
blog-service outbox ──┼──> activity-service pollers ──> inbox_messages (dedup)
record-service outbox┤         (per-source, staggered)        │
ai-studio outbox ─────┘                                          ▼
                                              ActivityProjector (background worker)
                                              · classify eventType → category/subtype
                                              · render title/meta via template map
                                              · INSERT ... ON CONFLICT (source_service, source_event_id) DO NOTHING
                                              · mark inbox processed
```

- **Pollers:** one `BackgroundService` per source service (4 total), each polls `{SOURCE}_OUTBOX_URL` with `X-Api-Key: <per-source key>`, tick 5s, batch 50. Identical pattern to `AuthInboxPollerJob` in record-service — generalized. Per-source outbox path: auth `/api/outbox`, others `/api/v1/outbox`.
- **Projector:** runs inline in each poller tick (insert → project → ack), plus a backlog drain of unprocessed inbox rows each tick. Retry with exponential backoff → dead-letter after 5 attempts (`RetryCount`/`Error` columns).
- **Payload formats:** .NET services emit `EventEnvelope` JSON strings; ai-studio emits flat JSON (`{jobId,userId,provider,model,...}`) — projector detects both shapes.
- **Idempotency:** DB unique constraint on `(source_service, source_event_id)` — safe under poller restarts and replays.
- **Ordering:** not strictly required (timeline sorts by `created_at`); cursor is per-source `last_event_id`.

---

## 6. API Surface

Base: `/api/v1/activity` — JWT bearer, owner-only (`userId` from token, never from client).

| Endpoint | Purpose | Prototype equivalent |
|---|---|---|
| `GET /api/v1/activity?type=&q=&cursor=&limit=` | Cursor-paginated feed, optional category filter + title/meta search | `GET /account/activity` |
| `GET /api/v1/activity/stats?period=week\|month\|all` | 4 stat cards: actions, articles_read, posts_published, community_replies | `GET /account/activity/stats` |
| `GET /api/v1/activity/trend?days=7` | `[{date, count}]` for bar chart | `GET /account/activity/trend` |
| `GET /api/v1/activity/breakdown?period=` | `[{category, count, pct}]` for top-types widget | `GET /account/activity/breakdown` |
| `GET /api/v1/activity/day-groups?cursor=` | Server-computed Today/Yesterday/This week buckets | grouping logic | ✅ implemented |

**Response shape (feed item):**
```json
{
  "id": "uuid",
  "category": "social",
  "subtype": "liked",
  "iconHint": "heart",
  "title": "Liked \"Scaling APIs\"",
  "meta": "by Daniel Okafor",
  "targetType": "post",
  "targetId": "...",
  "targetLabel": "Scaling APIs without the complexity",
  "createdAt": "2026-11-30T08:42:00Z",
  "deepLink": "/blog/scaling-apis"
}
```

`deepLink` is **computed server-side** from `target_type` + `target_id` via a link-resolver map (`post → /blog/{slug}`, `entry → /record/{username}/{section}/{slug}`, `user → /u/{username}`, `draft → /studio`). Frontend never constructs URLs.

**Day grouping:** computed server-side at query time (`Today`/`Yesterday`/`This week`/`Nov 28`) — never stored.

---

## 7. Security & Privacy

- **AuthN:** same JWT issuer/audience as record-service (`auth-service` / `portfolio-api`), JWKS + HS256-fallback-off pattern copied from record-service `Program.cs`.
- **AuthZ:** every endpoint scoped to `IAuthContext.Current.UserId`; no admin cross-user reads in v1 (add `?userId=` + admin claim later if needed).
- **Rate limits:** `RateLimitingMiddleware` copied from record-service — `/api/v1/activity` 120/min per-user, `/stats|/trend|/breakdown` 60/min per-user.
- **Data minimization:** `payload` jsonb stored for re-rendering but **never returned** by the API — only the projected fields.
- **PII:** `meta`/`title` rendered at ingest from event payloads; no raw emails/IPs stored in activity_events.
- **CSRF/origin:** ApiPilot middleware identical to record-service.
- **Inter-service:** `INTER_SERVICE_API_KEY_ACTIVITY` added to `InterServiceAuth.ConsumerKeys` in every producer service's outbox endpoint allowlist (they already accept per-consumer keys).

---

## 8. Library Decisions (ApiPilot + Portfolio.Resilience)

| Library | Used for | Where |
|---|---|---|
| **ApiPilot.AspNetCore/Core/Security 1.0.7** | JSON, correlation, exceptions, pagination, CSRF, origin policy, fetch metadata, OpenAPI | `Program.cs` — identical wiring to record-service |
| **Portfolio.Resilience 0.9.0** | `ExecuteInResilientTransactionAsync` for inbox-mark + event-insert atomicity | `ActivityProjector`, `ActivityService` write paths |

**Not used:** HtmlSanitizer (no HTML in activity — titles/metas are plain text, frontend escapes). StackExchange.Redis for stats caching (optional Phase 3).

**Lesson applied from record-service audit:**
- Rate-limit rules keyed per-user for authenticated routes (F-01/F-02 fix pattern).
- `ForwardLimit=1` + `FORWARDED_HEADERS_KNOWN_PROXIES` from day one (F-03).
- HS256 off when JWKS set (F-05).
- No dead DI registrations — every registered service must be injected somewhere.

---

## 9. Implementation Plan (phased, mirror progress here)

### Phase 0 — Scaffolding ✅ DONE (2026-11-30)
- [x] Create `services/activity-service/` solution: `ActivityService.API`, `.Application`, `.Domain`, `.Infrastructure` (mirror record-service layout)
- [x] `Program.cs`: ApiPilot + JWT(JWKS) + EF Core + Redis-optional + health checks + forwarded-headers hardening + `APIPILOT_FORCE_CSRF` flag
- [x] `Dockerfile` + `.env.example` + `render.yaml` entry (port 5293)
- [x] EF migration `InitialCreate`: `activity_events`, `inbox_messages` (schema `activity`)

### Phase 1 — Ingestion core ✅ DONE (2026-11-30)
- [x] `InboxProcessor` (stage/drain/mark, dedup on source_service+event_id)
- [x] `ActivityProjector`: envelope parse + `EventClassifier` (table-driven, ~30 rules) + `LinkResolver`
- [x] Generic `SourceOutboxPollerJob` — one instance per source (auth/blog/record/ai-studio), per-consumer ack
- [x] Unit tests: classifier mapping table + link resolver (`ActivityService.Tests`, 15 tests)

### Phase 2 — Read API ✅ DONE (2026-11-30)
- [x] `ActivityQueryService`: feed (cursor pagination, type/q filters, server day-groups) + stats + trend + breakdown
- [x] `GET /api/v1/activity` + `/stats` + `/trend` + `/breakdown` + `/day-groups` — JWT owner-only
- [x] `RateLimitingMiddleware` — per-user buckets (120/min feed, 60/min stats/trend/breakdown/day-groups)
- [x] Redis cache-aside for stats/trend/breakdown (5-min TTL, in-memory fallback)
- [x] Unit tests: `ActivityService.Tests` — classifier (8) + link resolver (7), 15/15 passing
- [ ] Integration tests — TODO

### Phase 3 — Event coverage expansion (partially done 2026-11-30)
- [x] Producer audit: blog emits post.created/updated/deleted/published/scheduled, reaction(+reacted), shared(+share), bookmarked, comment.created(+posted), user.followed(+follow), user.suspended/unsuspended, author.deleted; record emits profile/entry/section/member.deleted/media.uploaded/deleted; ai-studio emits ai.generation.completed + ai.automation.*; auth emits social.user.*/admin.*/security.*
- [x] New actor-side emits added: `blog.post.reacted`, `blog.post.share`, `blog.post.bookmarked`, `blog.comment.posted`, `blog.user.follow`, `record.media.uploaded/deleted`
- [x] Payload enrichment: postTitle/postSlug added to reaction/shared/comment events for deep links
- [x] Read-aggregation: finished_reading collapse per user+target+day
- [ ] `blog.post.viewed` emitter — no view-tracking endpoint exists yet; add when analytics view events are wired to outbox
- [ ] `activity.*` outbox emission? (only if other services need to react — defer)

### Phase 4 — Hardening & rollout
- [ ] Monthly partitioning on `activity_events`
- [ ] Retention job (cold archive >180d)
- [ ] Rate-limit + security audit (reuse MASTER AUDIT PROMPT)
- [ ] Frontend: `/account/activity` page consuming the API (separate task)
- [ ] Migrate `blog.dashboard` activity endpoint → activity-service (deprecate ad-hoc merge)

### Phase 5 — Future (not committed)
- [ ] Real-time push (SignalR/RSS) for live timeline
- [ ] Gamification hooks (XP, streaks, badges) reading from activity_events
- [ ] Admin cross-user activity inspection
- [ ] Public activity opt-in ("show my activity on my record")

---

## 10. Open Questions (need decisions before Phase 1)

1. **Read events volume** — ingest raw `post.viewed` or only "finished reading"? Recommend: ingest, aggregate in projector.
2. **ai-studio events** — does ai-studio emit outbox events today? If not, Phase 3 must add emitters there first.
3. **Blog view/like events** — confirm blog-service emits `post.viewed`/`reaction.created`/`post.bookmarked` to outbox (analytics events may be DB-only today — would need new emitters).
4. **Service name/port** — `activity-service`, port 5293 (next free after risk-service 5292)?
5. **DB** — shared cluster, own `activity` schema (recommended) vs own database?
