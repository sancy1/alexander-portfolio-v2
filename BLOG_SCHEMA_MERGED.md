# Blog Service — Merged Database Schema (Normalization of Both Developer Designs)

**Status:** Draft for review — becomes the EF Core migration blueprint
**Sources merged:**
- **Dev 1** — 25-table design, deep DDL detail (triggers, partial indexes, CHECK constraints, row estimates)
- **Dev 2** — 53-table inventory, broader domain coverage (security, analytics, media, moderation, API-key suite, outbox, AI provenance)
- **Platform truth** — `BLOG_AI_ADAPTATION.md` decisions D1–D7, `BLOG_AI_IMPLEMENTATION_PLAN.md`, and the live `landing_page` schema (canonical outbox pattern the notification-service ingestor already consumes)

Where the two developers disagreed, this document picks one model and records the rejected alternative. Nothing here is implemented yet.

> **RECONSTRUCTED SECTIONS WARNING:** Dev 2's sections 1–5.1 (its `users`, `posts`, `categories` detail) were truncated in transit and reconstructed from Dev 1's complete core tables + Dev 2's inventory. These remain marked **[RECONSTRUCTED]** until the original Dev 2 definitions are provided and diffed. Affected specs: `blog_members` (4.1), `posts`/`post_tags` (4.3), `categories`/`tags` (4.2 — Dev 2's tag fields merged, categories wholly from Dev 1).

---

## 1. Global normalization rules (apply to every table)

| Rule | Decision |
|---|---|
| Schema | Everything in `blog` schema. Dev 2's `security.*` tables are relocated to `blog.*` (D1: one schema per service; risk-service owns `risk`) |
| Naming | snake_case tables + columns, plural table names, `created_at`/`updated_at` timestamptz on every mutable table |
| IDs | `uuid` PK `gen_random_uuid()`; composite PK only for pure association tables with no lifecycle columns |
| Auth references | `author_id`/`user_id` are **logical** UUIDs referencing auth-service users — no cross-schema FK (schema isolation) |
| Cross-service refs | `job_id` → ai-studio, `report_id` etc. are logical UUIDs, no FK |
| Soft delete | `is_deleted boolean` + `deleted_at` + `deleted_reason`; posts additionally `permanent_delete_at` for the retention job |
| `updated_at` | Nullable, maintained by EF Core in app code — **except** outbox tables which mirror landing's DB trigger exactly |
| Triggers | Minimal: append-only guards (`post_versions`, `security_audit_logs`, `api_key_audit_log`) + `updated_at` on outbox tables only. All business logic (word count, slug, publish events, counter maintenance) lives in the application layer inside the EF transaction — same pattern as landing-page-service |
| Outbox events | Written by `OutboxEmitter` in the same EF transaction as the mutation. **No DB trigger inserts into outbox** (rejects Dev 1's `trg_posts_publish_event`) |
| Denormalized counters | `posts.*_count`, `comments.like_count` etc. are app-maintained inside the same transaction + nightly reconciliation job (Dev 2 warning F). Underlying rows remain source of truth |
| Full-text search | `pg_trgm` + `to_tsvector` GIN indexes on posts (verify extensions exist in Neon before first migration) |
| Rate limiting | Policy config in `api_rate_limit_policies`; counters in Redis only — never PG counters |

---

## 2. Conflict resolutions (Dev 1 vs Dev 2 vs platform)

| # | Topic | Dev 1 | Dev 2 | **Merged decision** |
|---|---|---|---|---|
| C1 | User/profile table | `author_profiles` (denormalized cache) | `blog.users` (blog-side profile) | **`blog_members`** — auth projection (id, username, display_name, avatar_url, role, status, synced_at) + optional profile fields (bio, website). Synced via auth outbox (plan S05). Rejects both names |
| C2 | Tags | slug + post_count + trigram | normalized_name + usage_count + description + is_active | Merge: keep slug, name, post_count, trigram; add normalized_name (UQ), description, is_active. `usage_count` dropped — `post_count` is the canonical counter |
| C3 | Comments | like/love counts, pinned, notify_replies, soft delete | status (published/pending/hidden/rejected), is_pinned, likes_count, replies_count, edited_at, deleted_by | Merge both: status machine + moderation fields from Dev 2; like_count/love_count/pinned/notify_replies from Dev 1; add replies_count, edited_at, deleted_by |
| C4 | Reactions model | Multi-type per target (like+love+helpful), like/dislike mutually exclusive via partial UQ + swap trigger | Exactly one reaction per user per target | **Dev 1 model** — richer, matches feature spec's 5 reaction types; keep like/dislike exclusivity. Swap logic in app code, not trigger |
| C5 | Article feedback | Folded into reactions (`helpful`/`not_helpful`) | Separate `post_feedback` table (helpful/love_it/not_helpful, UQ per user) | **Keep `post_feedback`** — distinct "was this useful" card UX; reactions stay social signals on posts+comments |
| C6 | Bookmarks | Composite PK (user_id, post_id) | Surrogate id + `collection_id` → `bookmark_collections` | **Dev 2 model** — collections are a real reader-dashboard feature |
| C7 | Follows | Composite PK (follower_id, following_id) + notify_on_publish | Surrogate id, `author_id` naming | Dev 1 shape: composite PK, `following_id` naming (target need not be an "author" role), keep notify_on_publish |
| C8 | Reading history | (user_id, post_id) PK, progress, read_at; trigger increments view_count | Surrogate id, progress_percent, last_position, started_at, last_read_at, completed_at, read_count | **Dev 2 fields** (position/completion/sessions matter for reading streaks) with UQ(user_id, post_id). **No view_count trigger** — views come from analytics_events |
| C9 | View tracking | `reading_history` insert → `posts.view_count++` | Separate `post_views` table + warning against arbitrary increments | **Neither** — single `analytics_events` table with `event_type='post.viewed'` + anonymous/session hashes; `posts.view_count` updated by aggregation job only |
| C10 | Outbox | `outbox_messages` + `outbox_consumers`, publish-via-trigger | `outbox_messages` (status/processed_at) + `outbox_consumers` | **Mirror `landing_page` exactly**: `outbox_messages` (event_id UQ, broker CHECK 'api', source_service CHECK 'blog-service', is_processed, retry fields, delivery_guarantee) + `outbox_message_consumers` (consumer_id fan-out). Required — notification-service ingestor already speaks this contract |
| C11 | Abuse/security home | `blog.abuse_flags` (simple) | `security.*` schema (6 tables: signals, cases, case_signals, actions, audit_logs, blocklist) | **Dev 2's 6-table model relocated to `blog` schema**; Dev 1's `abuse_flags` dropped (subsumed by abuse_signals/cases) |
| C12 | API key hash | Argon2id varchar(256) | HMAC-SHA256 + server pepper (recommended for high-entropy secrets) | **HMAC-SHA256 with pepper** (env `API_KEY_PEPPER`, outside DB). Keys are high-entropy random — fast keyed hash is correct; Argon2id reserved for passwords |
| C13 | API key lifecycle | `is_active` + `revoked_at` + `rate_limit_tier` | `status` enum (active/suspended/revoked/expired) | Merge: `status` enum + `revoked_at`/`revocation_reason` + `expires_at` + `last_used_at` + `rate_limit_tier` (free/standard/trusted — needed for tiered limits) |
| C14 | Scope catalogue | 8 scopes in CHECK | 13 finer scopes + `is_dangerous` flag | **Dev 2 catalogue** (posts:read/create/update/delete/publish/schedule, comments:read/moderate, media:read/upload, analytics:read, profile:read) mapped to plan §6.4 endpoints; `api_keys.scopes text[]` validated in app against catalogue |
| C15 | Key audit vs usage | `api_key_audit_log` (forensic: created/revoked/used/auth_failed + IP/UA) | `api_key_usage` (per-request: method, route_template, status, latency, request_id) | **Keep both** — different volumes/purposes: `api_key_usage` = metrics (partitionable), `api_key_audit_log` = append-only security forensics |
| C16 | Idempotency | `idempotency_keys` | `idempotency_records` (request_hash conflict detection, state machine) | **Dev 2 `idempotency_records`** — hash-mismatch → 409 is the correct semantic |
| C17 | `notification_preferences` | Present (~50k rows) | Absent | **Dropped** — notification-service owns preferences (Dev 2 decision A, platform architecture) |
| C18 | `post_views` | — | Present | **Dropped** — folded into `analytics_events` (C9) |
| C19 | `achievements` + `achievement_definitions` | Present (gamification badges) | Absent | **Deferred** — kept in inventory as optional post-MVP; not in v2.1 core scope |
| C20 | `hero_slides` | Present (blog homepage slider) | Absent | **Kept** — blog-owned homepage editorial; verify no overlap with landing-page hero content before implementing |
| C21 | Category model | `posts.category_id` single FK | Missing section (unknown) | **Single `category_id` for MVP** (Dev 1). If multi-select is required later, add `post_categories` join — do NOT ship both (Dev 1 warning #8) |
| C22 | Slug reuse | Partial UQ `WHERE is_deleted=false` | — | **Allowed** — partial unique index means a deleted post's slug can be reused |
| C23 | Comment depth | "one level MVP, schema supports arbitrary" | "configurable max depth in app" | **Configurable app-level limit (default 3)**; schema keeps `parent_id` self-FK |
| C24 | `updated_at` maintenance | DB triggers everywhere | App-managed | **App-managed via EF** (landing pattern); DB triggers only for append-only guards + outbox parity |

---

## 3. Final table inventory (55 → 53 tables after drops/defer)

Priority: **P0** = first production milestone · **P1** = core community · **P2** = extended · **P3** = deferred/optional

| # | Table | Domain | Src | Priority | Sprint area |
|---|---|---|---|---|---|
| 1 | `blog_members` | identity | C1 | P0 | S05 member projection |
| 2 | `user_preferences` | identity | D2 | P1 | reader dashboard |
| 3 | `user_blocks` | community | D2 | P2 | safety |
| 4 | `user_mutes` | community | D2 | P2 | safety |
| 5 | `categories` | taxonomy | D1 | P0 | S06 |
| 6 | `tags` | taxonomy | C2 | P0 | S06 |
| 7 | `posts` | core | D1 | P0 | S07–S10 |
| 8 | `post_tags` | core | both | P0 | S07 |
| 9 | `post_versions` | core | D1 | P0 | editor/autosave |
| 10 | `post_publication_history` | core | D2 | P1 | audit trail |
| 11 | `post_related_posts` | discovery | D2 | P2 | recommendations |
| 12 | `hero_slides` | editorial | D1 | P2 | blog homepage |
| 13 | `comments` | engagement | C3 | P0 | S11 |
| 14 | `comment_attachments` | engagement | D2 | P2 | composer |
| 15 | `comment_mentions` | engagement | D2 | P2 | @mentions |
| 16 | `reactions` | engagement | C4 | P0 | S12 |
| 17 | `bookmarks` | engagement | C6 | P0 | S13 |
| 18 | `bookmark_collections` | engagement | D2 | P1 | saved dashboard |
| 19 | `follows` | engagement | C7 | P0 | S14 |
| 20 | `shares` | engagement | both | P1 | analytics |
| 21 | `reading_history` | engagement | C8 | P1 | reader dashboard |
| 22 | `post_feedback` | engagement | C5 | P1 | article card |
| 23 | `post_mentions` | engagement | D2 | P2 | @mentions |
| 24 | `media_assets` | media | D2 | P0 | S15 image library |
| 25 | `media_asset_tags` | media | D2 | P1 | asset discovery |
| 26 | `post_media_assets` | media | D2 | P1 | post↔asset links |
| 27 | `newsletter_subscribers` | comms | D2 | P1 | email list |
| 28 | `newsletter_events` | comms | D2 | P1 | lifecycle audit |
| 29 | `content_reports` | moderation | D2 | P1 | community safety |
| 30 | `moderation_actions` | moderation | D2 | P1 | audit |
| 31 | `moderation_appeals` | moderation | D2 | P2 | appeals |
| 32 | `user_restrictions` | moderation | D2 | P1 | enforcement |
| 33 | `api_key_scopes` | external API | D2 | P0 | S29 key mgmt |
| 34 | `api_keys` | external API | C13 | P0 | S29 |
| 35 | `api_key_usage` | external API | D2 | P0 | S29 metrics |
| 36 | `api_key_audit_log` | external API | D1 | P0 | S29 forensics |
| 37 | `api_rate_limit_policies` | external API | D2 | P1 | tiered limits |
| 38 | `api_request_audits` | external API | D2 | P1 | high-value ops |
| 39 | `idempotency_records` | reliability | C16 | P0 | S29 write safety |
| 40 | `abuse_signals` | security | D2 | P1 | abuse module |
| 41 | `abuse_cases` | security | D2 | P1 | investigations |
| 42 | `abuse_case_signals` | security | D2 | P1 | evidence links |
| 43 | `abuse_actions` | security | D2 | P1 | enforcement |
| 44 | `security_audit_logs` | security | D2 | P1 | append-only audit |
| 45 | `security_blocklist` | security | D2 | P2 | persistent blocks |
| 46 | `analytics_events` | analytics | C9 | P1 | event store |
| 47 | `post_stats_daily` | analytics | both | P1 | aggregates |
| 48 | `author_stats_daily` | analytics | D2 | P2 | author analytics |
| 49 | `outbox_messages` | integration | C10 | P0 | S05 — **first migration** |
| 50 | `outbox_message_consumers` | integration | C10 | P0 | S05 — **first migration** |
| 51 | `inbound_event_inbox` | integration | D2 | P2 | future consumers |
| 52 | `post_ai_provenance` | integration | D2 | P1 | AI Studio link |
| 53 | `post_imports` | integration | D2 | P2 | import tracking |
| 54 | `achievement_definitions` | gamification | D1 | P3 | deferred |
| 55 | `achievements` | gamification | D1 | P3 | deferred |

**Dropped entirely:** `notification_preferences` (C17), `post_views` (C18), `abuse_flags` (C11), `idempotency_keys` (C16), Dev 1 `outbox_consumers` naming → `outbox_message_consumers` for landing parity.

---

## 4. Table specifications

Column format: `name type [null] [default] — notes`. Indexes listed as `UQ`/`IX` with columns. "app" = enforced in application layer.

### 4.1 Identity

#### `blog_members`
Auth user projection + blog profile. Synced from auth-service outbox events; blog never queries `public.*`.
```
id uuid PK — equals auth user id (logical ref, no FK)
username varchar(80) UQ
normalized_username varchar(80) UQ
email varchar(320) — cached for display only, never authoritative
avatar_url text
display_name varchar(120)
bio text
default null
website varchar(500) null
role varchar(20) — reader/author/admin (mirrors JWT role claim)
status varchar(20) — active/suspended/deleted
is_author boolean — can publish
synced_at timestamptz — last auth-event sync
auth_provider varchar(20) — google/github/etc
created_at timestamptz now()
updated_at timestamptz null
IX (status, is_author)
IX (created_at DESC) — newest members
```

#### `user_preferences`
```
user_id uuid PK — logical auth ref
reader_prefs jsonb — theme, font size, reduced motion
writer_prefs jsonb — editor defaults, autosave interval
email_prefs jsonb — digest frequency (delivery owned by notification-service)
updated_at timestamptz
created_at timestamptz now()
```

#### `user_blocks` / `user_mutes`
```
user_blocks: blocker_id uuid, blocked_id uuid, reason varchar(300) null, created_at — PK(blocker_id, blocked_id), CHECK blocker<>blocked
user_mutes:   muter_id uuid, muted_id uuid, created_at — PK(muter_id, muted_id), CHECK muter<>muted
IX on the "target" column for "who blocked/muted me" lookups
```

### 4.2 Taxonomy

#### `categories`
```
id uuid PK
gen_random_uuid()
name varchar(100)
slug varchar(120) UQ — CHECK slug ~ '^[a-z0-9]+(?:-[a-z0-9]+)*$'
description text null
icon varchar(80) null — icon key
accent varchar(120) null — tailwind gradient classes
sort_order int 0 — CHECK >= 0
post_count int 0 — denormalized, app-maintained, CHECK >= 0
is_active bool true
created_at / updated_at
IX (name)
```

#### `tags`
```
id uuid PK
gen_random_uuid()
name varchar(80)
normalized_name varchar(80) UQ — lowercase trimmed
slug varchar(100) UQ — CHECK slug regex
post_count int 0 — canonical counter (Dev 2 usage_count dropped)
description varchar(300) null
is_active bool true
created_at / updated_at
IX GIN trigram on name — autocomplete
```

#### `post_tags`
```
post_id uuid FK→posts ON DELETE CASCADE
tag_id uuid FK→tags ON DELETE CASCADE
PK(post_id, tag_id)
IX (tag_id, post_id) — tag-filter queries
```
Trigger-free: tag post_count maintained by app in same transaction.

### 4.3 Core: posts

#### `posts` — the canonical entity (Dev 1 base, merged)
```
id uuid PK
gen_random_uuid()
author_id uuid NOT NULL — logical auth ref (no FK)
title varchar(300)
slug varchar(350) — app-generated from title, UQ partial
excerpt text null
body_html text '' — sanitized HTML only
body_markdown text null — source markdown for editor round-trip
status varchar(20) 'draft' — CHECK IN (draft,scheduled,published,archived)
origin varchar(20) 'manual' — CHECK IN (manual,ai_assisted,autonomous,imported)
category_id uuid null FK→categories ON DELETE SET NULL — single-select MVP (C21)
cover_image_url text null — denormalized from media_assets
cover_asset_id uuid null — logical ref to media_assets (preferred going forward)
badge varchar(50) null — fallback cover text
accent varchar(120) null — fallback gradient
meta_title varchar(200) null
meta_description varchar(500) null
focus_keyword varchar(100) null
word_count int 0 — app-computed on save
read_minutes int 1 — app-computed (word_count/200, min 1)
featured bool false — CHECK: featured ⇒ status='published'
view_count bigint 0 — aggregation job only
like_count int 0
dislike_count int 0
comment_count int 0
share_count int 0
bookmark_count int 0
published_at timestamptz null — set on first publish
scheduled_at timestamptz null — CHECK: null OR status='scheduled' OR published_at NOT NULL
created_at / updated_at
is_deleted bool false
deleted_at / deleted_reason / permanent_delete_at — retention job
UQ ux_posts_slug (slug) WHERE is_deleted=false — slug reusable after delete (C22)
UQ ux_posts_author_title (author_id, lower(title)) WHERE is_deleted=false
IX (author_id) WHERE is_deleted=false
IX (status, published_at DESC) WHERE is_deleted=false — feed
IX (category_id, published_at DESC) WHERE status='published' AND is_deleted=false
IX (featured, published_at DESC) WHERE featured AND status='published' AND is_deleted=false
IX (scheduled_at) WHERE status='scheduled' AND is_deleted=false — scheduler scan
IX (origin)
IX GIN trigram title WHERE is_deleted=false
IX GIN tsvector('english', title||' '||coalesce(excerpt,'')||' '||body_html) — search
```
State machine (app-enforced): `draft → scheduled → published → archived`; `published → draft` allowed (unpublish); deleted is orthogonal soft-delete.

#### `post_versions` — append-only snapshots (autosave + AI assist + manual)
```
id uuid PK
post_id uuid FK→posts ON DELETE CASCADE
version_number int — app-assigned MAX+1 per post, UQ(post_id, version_number)
title varchar(300)
body_html text
body_markdown text null
excerpt text null
actor varchar(10) — CHECK IN (user,ai,system)
change_summary varchar(500) null
job_id uuid null — logical ai-studio job ref
created_at timestamptz now()
IX (post_id, created_at DESC)
APPEND-ONLY: DB trigger raises on UPDATE/DELETE (only immutability guard we keep)
```

#### `post_publication_history`
```
id uuid PK
post_id uuid FK→posts CASCADE
from_status varchar(20) null — null on create
to_status varchar(20)
actor_id uuid null — logical user/system
trigger varchar(30) — manual/schedule/api/ai/moderation
created_at timestamptz now()
IX (post_id, created_at DESC)
```

#### `post_related_posts`
```
id uuid PK
post_id uuid FK→posts CASCADE
related_post_id uuid FK→posts CASCADE
relationship_type varchar(30) 'related' — related/recommended/editorial
rank smallint 1
created_at
UQ (post_id, related_post_id, relationship_type)
CHECK post_id <> related_post_id
IX (post_id, relationship_type, rank)
```

#### `hero_slides`
```
id uuid PK
title varchar(200)
subtitle varchar(300) null
body_excerpt varchar(500) null
cover_image_url text null
featured_post_id uuid null — logical ref to posts
accent varchar(120) null
sort_order int 0
is_active bool true
starts_at / ends_at timestamptz null — scheduling window
created_at / updated_at
IX (is_active, sort_order)
```

### 4.4 Engagement

#### `comments` — merged C3
```
id uuid PK
post_id uuid FK→posts CASCADE
parent_id uuid null FK→comments CASCADE — self-ref, depth capped in app (C23)
author_id uuid — logical auth ref
body_html text — sanitized
body_markdown text null
status varchar(20) 'published' — CHECK IN (published,pending,hidden,rejected,deleted)
like_count int 0
dislike_count int 0 — added for symmetry with posts (Dev 1 had love only; normalize to like/dislike/love via reactions)
love_count int 0
replies_count int 0 — app-maintained
is_pinned bool false — post author or moderator
notify_replies bool true
edited_at timestamptz null
created_at / updated_at
is_deleted bool false
deleted_at / deleted_reason / deleted_by uuid null
CHECK parent_id <> id — enforced app-side too (trigger-free)
IX (post_id, created_at DESC) WHERE is_deleted=false — comment list
IX (post_id, like_count DESC) WHERE is_deleted=false — top comments
IX (parent_id, created_at) WHERE parent_id IS NOT NULL — replies
IX (author_id, created_at DESC) WHERE is_deleted=false
IX (post_id) WHERE is_pinned AND is_deleted=false — partial
IX (status, created_at) — moderation queue
```

#### `comment_attachments`
```
id uuid PK
comment_id uuid FK→comments CASCADE
media_asset_id uuid — logical ref to media_assets
attachment_type varchar(30) — image/code/file
created_at
IX (comment_id), IX (media_asset_id)
```

#### `comment_mentions`
```
id uuid PK
comment_id uuid FK→comments CASCADE
mentioned_user_id uuid — logical auth ref
mentioned_by_user_id uuid null
created_at
UQ (comment_id, mentioned_user_id)
IX (mentioned_user_id, created_at DESC)
```

#### `reactions` — Dev 1 model (C4)
```
id uuid PK
user_id uuid — logical auth ref
post_id uuid null FK→posts CASCADE
comment_id uuid null FK→comments CASCADE
type varchar(20) — CHECK IN (like,dislike,love,helpful,not_helpful)
created_at
CHECK exactly one of post_id/comment_id is set: (post_id IS NOT NULL) <> (comment_id IS NOT NULL)
UQ (user_id, post_id, type) WHERE post_id IS NOT NULL
UQ (user_id, comment_id, type) WHERE comment_id IS NOT NULL
UQ (user_id, post_id) WHERE post_id IS NOT NULL AND type IN ('like','dislike') — like/dislike exclusivity
UQ (user_id, comment_id) WHERE comment_id IS NOT NULL AND type IN ('like','dislike')
IX (post_id, type) WHERE post_id IS NOT NULL
IX (comment_id, type) WHERE comment_id IS NOT NULL
IX (user_id, created_at DESC)
```
Like→dislike swap = delete+insert in one transaction (app code). Counts on posts/comments updated in same transaction.

#### `bookmarks` + `bookmark_collections` — Dev 2 model (C6)
```
bookmark_collections:
  id uuid PK, user_id uuid, name varchar(100), description varchar(300) null,
  is_default bool false, created_at, updated_at
  UQ partial (user_id) WHERE is_default — one default per user
  IX (user_id, created_at DESC)

bookmarks:
  id uuid PK
  user_id uuid, post_id uuid FK→posts CASCADE, collection_id uuid null FK→bookmark_collections CASCADE
  created_at
  UQ (user_id, post_id, collection_id) — NULL collection handled via two partial UQs:
    UQ (user_id, post_id) WHERE collection_id IS NULL
    UQ (user_id, post_id, collection_id) WHERE collection_id IS NOT NULL
  IX (user_id, created_at DESC), IX (post_id)
```

#### `follows` — Dev 1 shape (C7)
```
follower_id uuid — logical auth ref
following_id uuid — logical auth ref
notify_on_publish bool true
created_at
PK(follower_id, following_id)
CHECK follower_id <> following_id
IX (following_id, created_at DESC) — followers list
IX (follower_id, created_at DESC) — following list
```

#### `shares`
```
id uuid PK
user_id uuid null — null = anonymous
post_id uuid FK→posts CASCADE
platform varchar(20) — CHECK IN (twitter,linkedin,facebook,copy_link,other)
referrer_code varchar(100) null — Dev 2 addition
created_at
IX (post_id, created_at DESC), IX (user_id, created_at DESC), IX (platform, created_at DESC)
```

#### `reading_history` — Dev 2 fields (C8)
```
id uuid PK
user_id uuid, post_id uuid FK→posts CASCADE
progress_percent numeric(5,2) 0 — CHECK 0..100
last_position int 0 — scroll/section marker
started_at timestamptz now()
last_read_at timestamptz now()
completed_at timestamptz null — set at >=90%
read_count int 1
UQ (user_id, post_id)
IX (user_id, last_read_at DESC) — history list
IX (post_id, last_read_at DESC)
```

#### `post_feedback` — article "was this useful" card (C5)
```
id uuid PK
post_id uuid FK→posts CASCADE
user_id uuid
feedback_type varchar(30) — helpful/love_it/not_helpful
created_at / updated_at
UQ (post_id, user_id) — one feedback per user per post (change = update)
IX (post_id, feedback_type)
```

#### `post_mentions`
```
id uuid PK
post_id uuid FK→posts CASCADE
mentioned_user_id uuid — logical auth ref
mentioned_by_user_id uuid null
created_at
UQ (post_id, mentioned_user_id)
IX (mentioned_user_id, created_at DESC)
```

### 4.5 Media

#### `media_assets`
```
id uuid PK
owner_id uuid null — logical auth ref; null = platform-owned
name varchar(200)
description varchar(500) null
storage_provider varchar(40) — imagekit/s3
provider_asset_id varchar(255)
url text
thumbnail_url text null
mime_type varchar(100)
file_size_bytes bigint
width int null / height int null
source varchar(30) 'uploaded' — uploaded/generated/stock
visibility varchar(20) 'private' — private/public/shared (open decision #2)
status varchar(20) 'active' — active/quarantined/deleted
alt_text varchar(500) null
used_count bigint 0
created_at / updated_at / deleted_at
UQ (storage_provider, provider_asset_id)
IX (owner_id, created_at DESC), IX (source, created_at DESC), IX (status)
```

#### `media_asset_tags`
```
asset_id uuid FK→media_assets CASCADE
tag_id uuid — logical ref to tags (same schema, FK ok)
PK(asset_id, tag_id)
IX (tag_id, asset_id)
```

#### `post_media_assets`
```
id uuid PK
post_id uuid FK→posts CASCADE
asset_id uuid — logical ref to media_assets
usage_type varchar(30) — cover/inline/attachment
sort_order int 0
caption varchar(500) null
created_at
IX (post_id, usage_type, sort_order), IX (asset_id)
UQ partial (post_id) WHERE usage_type='cover' — one cover per post
```

### 4.6 Newsletter

#### `newsletter_subscribers` — Dev 2 (double opt-in)
```
id uuid PK
user_id uuid null — linked account if registered
email varchar(320)
normalized_email varchar(320) UQ — lowercase trimmed
status varchar(20) 'pending' — pending/confirmed/unsubscribed/bounced
confirmation_token_hash varchar(255) null — never store raw token
confirmation_expires_at timestamptz null
confirmed_at / unsubscribed_at timestamptz null
source varchar(50) null — homepage/sidebar/article
consent_text_version varchar(30) null
created_at / updated_at
IX (status, created_at DESC), IX (user_id)
```

#### `newsletter_events`
```
id uuid PK
subscriber_id uuid FK→newsletter_subscribers CASCADE
event_type varchar(30) — subscribed/confirmed/unsubscribed/bounced
metadata jsonb '{}'
created_at
IX (subscriber_id, created_at DESC), IX (event_type, created_at DESC)
```

### 4.7 Moderation

#### `content_reports`
```
id uuid PK
reporter_id uuid null — logical auth ref
target_type varchar(20) — post/comment/user
target_id uuid — polymorphic, app-validated (no FK possible)
reason_code varchar(50) — spam/harassment/misinformation/copyright/other
details varchar(2000) null
status varchar(20) 'open' — open/reviewing/actioned/dismissed
assigned_to uuid null — moderator
resolved_at timestamptz null
created_at
IX (status, created_at), IX (target_type, target_id), IX (reporter_id, created_at DESC)
```

#### `moderation_actions`
```
id uuid PK
moderator_id uuid — logical auth ref
target_type varchar(20) — user/post/comment
target_id uuid
action_type varchar(40) — hide/restore/remove/suspend/restrict/warn
reason varchar(1000)
duration_until timestamptz null — temporary actions
report_id uuid null — logical ref to content_reports
metadata jsonb '{}'
created_at
IX (target_type, target_id, created_at DESC), IX (moderator_id, created_at DESC), IX (action_type, created_at DESC)
```

#### `moderation_appeals`
```
id uuid PK
moderation_action_id uuid — logical ref to moderation_actions
user_id uuid
appeal_text text
status varchar(20) 'pending' — pending/accepted/rejected
reviewed_by uuid null / reviewed_at timestamptz null
decision_note varchar(1000) null
created_at
IX (user_id, created_at DESC), IX (status, created_at)
```

#### `user_restrictions`
```
id uuid PK
user_id uuid — logical auth ref
restriction_type varchar(40) — comment/publish/api/account
reason varchar(1000)
starts_at timestamptz now()
expires_at timestamptz null — null = indefinite
created_by uuid null / revoked_at / revoked_by uuid null
created_at
IX (user_id, restriction_type, expires_at)
IX partial active: (user_id) WHERE revoked_at IS NULL AND (expires_at IS NULL OR expires_at > now())
```

### 4.8 External API key suite

#### `api_key_scopes` — catalogue (seeded)
```
code varchar(50) PK — posts:read, posts:create, posts:update, posts:delete,
                     posts:publish, posts:schedule, comments:read, comments:moderate,
                     media:read, media:upload, analytics:read, profile:read
description varchar(300)
category varchar(30) — posts/comments/media/analytics/profile
is_dangerous bool false — publish/delete/schedule/modate = true (require re-auth to grant)
is_active bool true
CHECK code IN (...13 codes...)
```

#### `api_keys` — merged C12/C13
```
id uuid PK
user_id uuid — logical auth ref (owner)
name varchar(100) — user label
key_prefix varchar(20) UQ — format bp_{live|test}_{8 hex} — CHECK regex
key_hash varchar(128) UQ — HMAC-SHA256(secret, API_KEY_PEPPER); pepper in env, never DB
scopes text[] — validated against api_key_scopes in app
status varchar(20) 'active' — active/suspended/revoked/expired
rate_limit_tier varchar(20) 'free' — free/standard/trusted
expires_at timestamptz null — CHECK expires_at IS NULL OR expires_at > created_at
last_used_at timestamptz null
last_used_ip_hash varchar(128) null — privacy-preserving
is_active bool true — quick toggle (status is authoritative; kept for cheap filtering)
revoked_at timestamptz null
revocation_reason varchar(300) null
created_at / updated_at
IX (user_id, created_at DESC)
IX (status, expires_at) WHERE status='active'
IX (last_used_at DESC)
Plaintext key returned ONCE at creation. Never stored, never logged, never in audit metadata.
```

#### `api_key_usage` — per-request metrics (Dev 2)
```
id uuid PK
api_key_id uuid FK→api_keys SET NULL
user_id uuid
http_method varchar(10)
route_template varchar(250) — template not raw URL (no PII in paths)
status_code smallint
request_id varchar(100) null — correlation
latency_ms int null
created_at
IX (api_key_id, created_at DESC), IX (user_id, created_at DESC), IX (status_code, created_at DESC)
PARTITION BY MONTH when volume warrants (post-MVP)
```

#### `api_key_audit_log` — append-only forensics (Dev 1)
```
id uuid PK
key_id uuid null FK→api_keys SET NULL — survive key deletion
user_id uuid null
action varchar(50) — CHECK IN (created,revoked,rotated,used,auth_failed,expired,suspended)
ip_address inet null — forensic only (not hashed here; this IS the security log)
user_agent text null
endpoint varchar(300) null
status_code int null — CHECK 100..599
metadata jsonb '{}' — sanitized, NEVER secrets/tokens
created_at
IX (key_id, created_at DESC), IX (user_id, created_at DESC), IX (action, created_at DESC)
APPEND-ONLY trigger (UPDATE/DELETE → raise)
```

#### `api_rate_limit_policies` — config only; counters in Redis
```
id uuid PK
name varchar(100) UQ
scope_type varchar(30) — global/user/api_key/route
requests_limit int
window_seconds int
burst_limit int null
route_pattern varchar(250) null
is_active bool true
created_at / updated_at
IX (is_active, scope_type)
```

#### `api_request_audits` — high-value write ops
```
id uuid PK
user_id uuid null
api_key_id uuid null FK→api_keys SET NULL
request_id varchar(100) null
operation varchar(100) — e.g. posts.publish, posts.delete
resource_type varchar(50)
resource_id uuid null
outcome varchar(20) — success/rejected/failed
reason_code varchar(80) null
created_at
IX (user_id, created_at DESC), IX (resource_type, resource_id), IX (outcome, created_at DESC)
```

#### `idempotency_records` — Dev 2 (C16)
```
id uuid PK
user_id uuid
api_key_id uuid null FK→api_keys SET NULL
idempotency_key varchar(255) — client-supplied (Idempotency-Key header)
request_hash varchar(128) — hash of normalized request
http_method varchar(10)
route_template varchar(250)
response_status smallint null
response_reference uuid null — created/updated resource id
state varchar(20) 'processing' — processing/completed/failed
expires_at timestamptz — TTL cleanup job
created_at / updated_at
UQ (user_id, idempotency_key)
IX (expires_at), IX (api_key_id, created_at DESC)
Same key + different request_hash → 409 Conflict (never re-execute)
```

### 4.9 Abuse & security (blog schema — C11)

#### `abuse_signals`
```
id uuid PK
user_id uuid null — logical auth ref
api_key_id uuid null FK→api_keys SET NULL
signal_type varchar(80) — e.g. api_key_burst, comment_spam, publish_anomaly
severity varchar(20) — low/medium/high/critical
source varchar(40) — api/web/worker
ip_hash varchar(128) null — hashed, privacy-preserving
user_agent_hash varchar(128) null
request_id varchar(100) null
evidence jsonb '{}' — sanitized
occurred_at / detected_at timestamptz
IX (signal_type, detected_at DESC), IX (severity, detected_at DESC),
IX (user_id, detected_at DESC), IX (api_key_id, detected_at DESC)
```

#### `abuse_cases`
```
id uuid PK
user_id uuid null
api_key_id uuid null
case_type varchar(80)
severity varchar(20)
status varchar(20) 'open' — open/investigating/resolved/false_positive
summary varchar(1000)
assigned_to uuid null
opened_at timestamptz now() / resolved_at null
IX (status, severity, opened_at DESC), IX (user_id, opened_at DESC)
```

#### `abuse_case_signals`
```
case_id uuid FK→abuse_cases CASCADE
signal_id uuid FK→abuse_signals CASCADE
linked_at timestamptz now()
PK(case_id, signal_id)
```

#### `abuse_actions`
```
id uuid PK
case_id uuid null FK→abuse_cases SET NULL
user_id uuid null
api_key_id uuid null
action_type varchar(40) — throttle/challenge/suspend_key/restrict_user/block_request
reason_code varchar(80)
policy_version varchar(50) null
automatic bool true
starts_at / expires_at / revoked_at timestamptz null
created_at
IX (user_id, created_at DESC), IX (api_key_id, created_at DESC), IX (expires_at) — expiry sweeper
```

#### `security_audit_logs` — append-only
```
id uuid PK
actor_user_id uuid null
actor_type varchar(30) — user/admin/system/api_key
action varchar(100)
resource_type varchar(80)
resource_id uuid null
request_id varchar(100) null
ip_hash varchar(128) null
metadata jsonb '{}' — NEVER secrets/passwords/tokens/full payloads
created_at
IX (actor_user_id, created_at DESC), IX (resource_type, resource_id, created_at DESC), IX (action, created_at DESC)
APPEND-ONLY trigger
```

#### `security_blocklist`
```
id uuid PK
identifier_type varchar(30) — ip_hash/user_id/api_key_id
identifier_hash varchar(255)
reason varchar(500)
starts_at / expires_at timestamptz null
created_by uuid null
created_at
UQ (identifier_type, identifier_hash)
IX (expires_at)
```

### 4.10 Analytics

#### `analytics_events` — absorbs Dev 2 `post_views` (C9)
```
id uuid PK — or BIGSERIAL if volume demands (decide at implementation; uuid default)
event_type varchar(60) — post.viewed/post.read/post.liked/comment.created/post.shared/bookmark.created/...
post_id uuid null FK→posts SET NULL — survive post deletion for stats
user_id uuid null — logical auth ref
anonymous_id_hash varchar(128) null
session_id_hash varchar(128) null
source varchar(40) null — web/api/mobile/system
metadata jsonb '{}' — sanitized (e.g. progress_percent for post.read)
occurred_at timestamptz now()
IX (post_id, occurred_at DESC), IX (user_id, occurred_at DESC),
IX (event_type, occurred_at DESC), IX (occurred_at)
PARTITION BY MONTH when volume warrants
Retention policy defined before launch (Dev 2 recommendation)
```

#### `post_stats_daily`
```
post_id uuid FK→posts CASCADE
stat_date date
views bigint 0
unique_views bigint 0 — session/user dedup estimate
reads bigint 0
likes bigint 0 / dislikes bigint 0 / comments bigint 0 / shares bigint 0 / bookmarks bigint 0
average_read_percent numeric(5,2) 0
updated_at timestamptz now()
PK(post_id, stat_date)
IX (stat_date DESC)
```

#### `author_stats_daily`
```
author_id uuid — logical auth ref
stat_date date
published_posts int 0
views / reads / likes / comments / shares bigint 0
new_followers int 0
updated_at
PK(author_id, stat_date)
IX (stat_date DESC)
```

### 4.11 Integration

#### `outbox_messages` — **mirror `landing_page.outbox_messages` column-for-column** (C10)
```
id uuid PK
event_id uuid UQ — public event id, dedup key for consumers
event_type varchar(100) — blog.post.published etc.
routing_key varchar(100)
broker varchar(50) — CHECK = 'api'
source_service varchar(50) — CHECK = 'blog-service'
correlation_id uuid null
causation_id uuid null — inbox event that caused this
payload jsonb — full event envelope (camelCase per platform contract)
payload_size_bytes int null
is_processed bool false — legacy single-consumer flag (kept for parity)
processed_at timestamptz null — CHECK consistency with is_processed
published_at timestamptz null
retry_count int 0 / max_retries int
next_retry_at timestamptz null
last_error text null / error_details jsonb null / headers jsonb '{}'
delivery_guarantee varchar(20) — 'at_least_once'
version int 0 — optimistic lock
created_at / updated_at — updated_at via DB trigger (landing parity)
IX partial pending: (created_at) WHERE NOT is_processed — consumer poll
IX (event_type, created_at DESC)
```

#### `outbox_message_consumers` — mirror landing (fan-out per consumer)
```
id uuid PK
outbox_message_id uuid FK→outbox_messages CASCADE
consumer_id varchar(100) — e.g. 'notification-service', 'ai-studio'
processed_at timestamptz null
created_at
UQ (outbox_message_id, consumer_id)
IX (consumer_id, processed_at) — consumer poll: WHERE processed_at IS NULL
```

#### `inbound_event_inbox` — dedup for events blog consumes (future: auth user.deleted, ai job.completed)
```
id uuid PK
source_service varchar(80)
event_id uuid — original producer event id
event_type varchar(150)
payload jsonb
status varchar(20) 'received' — received/processed/failed
received_at / processed_at timestamptz null
last_error varchar(1000) null
UQ (source_service, event_id)
IX (status, received_at)
```

#### `post_ai_provenance` — blog-side record of AI Studio jobs (no AI tables in blog — Dev 2 decision B)
```
id uuid PK
post_id uuid FK→posts CASCADE
ai_service_job_id uuid null — logical ref, UQ partial WHERE NOT NULL
ai_service_request_id varchar(120) null
generation_mode varchar(30) — ai_assisted/autonomous
provider_reference varchar(100) null — non-secret only
created_by_user_id uuid null — logical auth ref
created_at
IX (post_id), IX (created_by_user_id, created_at DESC)
NEVER store: prompts with private data, LLM keys, token accounting
```

#### `post_imports`
```
id uuid PK
user_id uuid — logical auth ref
post_id uuid null FK→posts SET NULL — populated on success
source_type varchar(30) — markdown/html/url
source_reference text null
status varchar(20) 'pending' — pending/processing/completed/failed
error_message varchar(1000) null
created_at / completed_at timestamptz null
IX (user_id, created_at DESC), IX (status, created_at), IX (post_id)
```

### 4.12 Deferred (P3)

#### `achievement_definitions` / `achievements`
Dev 1 design retained as-is pending scope decision (open question #9). Not in first production milestone.

---

## 5. Migration order (dependency-ordered, maps to sprint plan)

| Migration | Tables | Sprint |
|---|---|---|
| M01 | `outbox_messages`, `outbox_message_consumers` | S02 skeleton — **first, everything depends on eventing** |
| M02 | `blog_members` | S05 (needs auth outbox upgrade S00) |
| M03 | `categories`, `tags` | S06 |
| M04 | `posts`, `post_tags` | S07 |
| M05 | `post_versions`, `post_publication_history` | editor core |
| M06 | `comments`, `comment_attachments`, `comment_mentions` | S11 |
| M07 | `reactions`, `post_feedback` | S12 |
| M08 | `bookmarks`, `bookmark_collections`, `follows`, `shares`, `reading_history`, `post_mentions` | S13–S14 |
| M09 | `media_assets`, `media_asset_tags`, `post_media_assets` | S15 |
| M10 | `newsletter_subscribers`, `newsletter_events` | comms |
| M11 | `content_reports`, `moderation_actions`, `moderation_appeals`, `user_restrictions` | safety |
| M12 | `api_key_scopes` (seed), `api_keys`, `api_key_usage`, `api_key_audit_log`, `api_rate_limit_policies`, `api_request_audits`, `idempotency_records` | S29 |
| M13 | `abuse_signals`, `abuse_cases`, `abuse_case_signals`, `abuse_actions`, `security_audit_logs`, `security_blocklist` | abuse module |
| M14 | `analytics_events`, `post_stats_daily`, `author_stats_daily` | analytics |
| M15 | `inbound_event_inbox`, `post_ai_provenance`, `post_imports`, `post_related_posts`, `hero_slides`, `user_preferences`, `user_blocks`, `user_mutes` | later phases |
| M16 | `achievement_definitions`, `achievements` | deferred |

EF Core migrations via `dotnet ef` (D7). Review generated SQL before applying to Neon. Extensions: `pg_trgm` only if trigram indexes are kept (verify installed); **`uuid-ossp` NOT required** — `gen_random_uuid()` is built-in on modern PostgreSQL (condition B).

---

## 6. Open decisions

### 6a. APPROVED (2026-11-28, with conditions)

| # | Question | Decision | Conditions attached |
|---|---|---|---|
| 1 | Guest access | **APPROVED** — guests read public content only; ALL writes require auth | — |
| 8 | Category model | **APPROVED** — single `posts.category_id` for MVP; M2M join only if demonstrated need | — |
| 12 | API key hash | **APPROVED** — HMAC-SHA256 + pepper outside DB | High-entropy CSPRNG secrets; plaintext shown once; digest only stored; pepper in protected config/secrets manager (env `API_KEY_PEPPER`); expiry/rotation/revocation/suspension supported; scopes + rate limits enforced per key AND per account |
| 9 | Achievements | **APPROVED** — deferred post-MVP (P3) | — |

### 6b. STILL OPEN — not yet formally resolved (8 remaining)

| # | Question | Working recommendation (pending your confirmation) |
|---|---|---|
| 2 | Media default visibility | private per owner; platform assets explicitly public |
| 3 | Soft-delete retention | 30 days via `permanent_delete_at` sweeper |
| 4 | API keys publish directly? | yes, only with `posts:publish` scope (`is_dangerous`) |
| 5 | Slug reuse after deletion | allowed (partial UQ designed for it) |
| 6 | View uniqueness | user OR session, 30-min dedup window |
| 7 | Comment depth | configurable, default 3 |
| 10 | `hero_slides` ownership | blog homepage only — confirm no overlap with landing hero |
| 11 | `analytics_events.id` type | bigserial if volume justifies; uuid OK for MVP |

**Status:** 4/12 resolved. Migrations blocked on review of remaining 8 + reconstructed-section diff (if Dev 2 originals arrive).

---

## 7. What this replaces / relationship to prior docs

- Supersedes both developers' raw table lists as the **implementation blueprint**
- Dev 1's deep DDL (triggers, partial indexes, CHECKs) preserved where it survived normalization
- Dev 2's breadth (security, analytics, media, moderation, API suite) preserved and relocated into `blog` schema
- Platform adaptation doc (D1–D7) enforced throughout: schema isolation, logical cross-service refs, app-level outbox, EF migrations
- Implementation plan sprint mapping in §5 — no sprint scope changes required
