# Blog Service

Full-featured **blogging platform** — posts, comments, collections, engagement
(likes/bookmarks), moderation, newsletters, analytics, public API keys, and RSS feeds.
Authors sync from auth-service; published posts emit `blog.*` events to the activity feed.

- **Port:** `5290` (`ASPNETCORE_URLS`)
- **Stack:** .NET 10 / ASP.NET Core, EF Core 10 + Npgsql (PostgreSQL), ApiPilot 1.0.7,
  Portfolio.Resilience 0.9.0, JWT (JWKS RS256 + HS256 fallback), Redis (optional)
- **Schema:** `blog` (`DB_SCHEMA=blog`)

---

## 1. Feature Overview

### Public surface (anonymous / visitor)

| Feature | Endpoint area | Description |
|---|---|---|
| Posts | `/api/v1/blog/posts` | Published post listing, detail, slug lookup, tag/category filters. |
| RSS feed | `/api/v1/blog/feed/{username}` | Per-author RSS 2.0 feed (CDATA-escaped). |
| Comments | comments endpoints | Read published comments; authenticated users comment. |
| Engagement | engagement endpoints | Likes, bookmarks, views (idempotent). |
| Collections | collections endpoints | Public reading lists / curated collections. |
| Search | comment/post search | Full-text search endpoints. |

### Authenticated user surface

| Feature | Endpoint area | Description |
|---|---|---|
| My posts | posts (owner) | Create/edit/publish/schedule/delete own posts; drafts, scheduled publishing. |
| Comments | comments (owner) | Post/edit/delete own comments; reply threads. |
| Engagement | engagement (owner) | Like/bookmark own interactions. |
| Collections | collections (owner) | Create/manage own collections. |
| Settings | settings | Per-user blog preferences. |
| Reports | reports | Flag content for moderation. |
| Dashboard | dashboard | Author stats overview. |
| Analytics | analytics | Post-level analytics (views, engagement). |
| API keys | api-keys | Create/revoke keys for the public API (per-key rate limits). |
| Media | media | ImageKit uploads for post images (magic-byte sniffing, 10 MB cap). |
| Newsletter | newsletter | Subscribe/unsubscribe management. |

### Admin surface (`Admin` JWT role)

- Moderation queue: approve/reject/hide comments and posts.
- Achievements/badges management.
- Global settings, member management.
- Health dependency checks.

### Inter-service surface (API-key auth, `X-Api-Key`)

| Endpoint | Purpose |
|---|---|
| `GET /api/v1/outbox/pending?consumer=` | Poll outbox (consumers: `activity-service`, `notification-service`, `ai-studio`) |
| `POST /api/v1/outbox/ack` | Per-consumer ack |
| `GET /api/v1/outbox/status?consumer=` | Pending/processed counts |
| `POST /api/v1/events/inbound` | Inbound event ingest → inbox → handler registry |
| Internal endpoints | Service-to-service reads (e.g. author posts for record-service Blog tab) |

---

## 2. Architecture

```
BlogService.API               Controllers (public + owner + admin + external API-key),
│                             JWT auth, ApiPilot middleware, rate limiting
├── Controllers/              Posts, Comments, CommentSearch, Collections, Engagement,
│                             Moderation, Analytics, Dashboard, ApiKeys, Media, Newsletter,
│                             Reports, Settings, Events, Outbox, Health,
│                             External* (API-key public API)
├── Middleware/               RateLimitingMiddleware, SecurityHeadersMiddleware
├── Security/                 AuthContextAccessor, AuthorizationHandlers
│                             (OwnerOnly / AdminOnly / UserOrAdmin), ApiKeyContext,
│                             ApiKeyRateLimitService, SecurityEventLogger
└── DTOs/

BlogService.Application        Contracts: services, IAuthContext, IRateLimiter,
│                              IOutboxEmitter, IInboxProcessor, IEventHandler(Registry),
│                              IContentSanitizer, ICorrelationContext
└── Common/                    DatabaseSettings, EventEnvelope

BlogService.Domain             Entities: BlogMember, Post, Comment, Collection,
│                              Engagement, MediaAsset, ApiKey, Outbox/Inbox, …
└── (no dependencies)

BlogService.Infrastructure
├── Persistence/              AppDbContext (schema "blog"), connection manager,
│   ├── Configurations/       EF mappings
│   └── Migrations/
├── Services/                 MemberSyncService, PostService, CommentService,
│                             EngagementService, ModerationService, AchievementService,
│                             CollectionService, ApiKeyService, IdempotencyService,
│                             MediaService, ImageKitService, UrlImportService,
│                             BlogPostsService (author aggregation)
├── BackgroundServices/       AuthInboxPollerJob (auth outbox → members),
│                             ScheduledPostPublisherJob (draft → published at publish_at),
│                             PostStatsRollupJob (view/engagement rollups)
├── Events/Handlers/          SocialUser* handlers (auth → member projection)
├── Outbox/Inbox/             OutboxEmitter, InboxProcessor, EventHandlerRegistry
├── Resilience/               ExecuteInResilientTransactionAsync
├── Caching/                  Redis connection + startup verifier
├── Security/                 RedisRateLimiter, HtmlContentSanitizer
└── Logging/                  Structured sinks + SensitiveDataScrubber
```

### Member sync (auth federation)

Same pattern as record-service: `AuthInboxPollerJob` polls auth-service outbox for
`social.user.*` events → `blog.inbox_messages` → handlers project into `blog_members`.
Member status gates publishing.

### Scheduled publishing

`ScheduledPostPublisherJob` promotes `scheduled` posts to `published` when
`publish_at` passes — no manual cron needed.

---

## 3. Data Model

Schema `blog`. Core tables:

| Table | Purpose |
|---|---|
| `blog_members` | Local projection of auth users (authors) |
| `posts` | Blog posts: title, slug (unique), body (sanitized HTML/markdown), status (draft/scheduled/published/archived), `publish_at`, tags, cover image, SEO fields |
| `comments` | Threaded comments: `post_id`, `parent_id`, `member_id`, body, status (pending/approved/rejected), moderation fields |
| `collections` / `collection_items` | Curated reading lists |
| `engagement` | Likes, bookmarks, views (idempotent per member+target) |
| `media_assets` | ImageKit metadata (folder `blog`) |
| `api_keys` | Public API keys: hashed secret, scopes, rate limits, `last_used_at` |
| `newsletter_subscribers` | Email subscriptions |
| `reports` | Content reports for moderation |
| `post_stats` | Rolled-up view/engagement counters |
| `outbox_messages` / `outbox_message_consumers` | Transactional outbox (`source_service='blog-service'`) |
| `inbox_messages` | Inbound event staging |

---

## 4. Security Model

- **Ownership** — `OwnerOnlyHandler` server-side ownership checks; admins bypass.
- **Member status** — writes require an `active` `blog_members` row.
- **Content sanitization** — `HtmlContentSanitizer` allowlist on post bodies and comments.
- **Rate limiting** — per-user on writes, per-IP on public reads, per-API-key on external API
  (`ApiKeyRateLimitService`), endpoint rules in `RateLimitingMiddleware`.
- **Idempotency** — `IdempotencyService` dedups mutating requests (engagement, comments).
- **API keys** — hashed at rest, scoped, revocable, per-key rate limits.
- **Uploads** — magic-byte sniffing, 10 MB cap, ImageKit folder isolation.
- **Inter-service** — per-consumer `X-Api-Key` with fixed-time comparison.

---

## 5. Events

Outbound (`blog.*`, `source_service='blog-service'`):

| Event | Emitted on | Activity classification |
|---|---|---|
| `blog.post.published` | post goes live (incl. scheduled) | writing / post_published |
| `blog.post.updated` / `.deleted` | post lifecycle | writing / post_* |
| `blog.comment.created` | new comment | writing / comment_created |
| `blog.media.uploaded` / `.deleted` | media lifecycle | writing / media_* |

Inbound (from auth-service outbox): `social.user.*` → member projection.

---

## 6. Configuration

See `BlogService.API/.env.example`. Key variables:

| Variable | Purpose |
|---|---|
| `DATABASE_URL` | Neon Postgres (shared DB, `blog` schema) |
| `DB_SCHEMA` | `blog` |
| `JWT_SECRET` / `JWKS_URL` / `JWT_ISSUER` / `JWT_AUDIENCE` | JWT validation |
| `INTER_SERVICE_API_KEY_<SVC>` | Per-consumer keys (incl. `INTER_SERVICE_API_KEY_PROJECT`) |
| `AUTH_SERVICE_URL` / `AUTH_OUTBOX_URL` / `AUTH_OUTBOX_ACK_URL` | Auth outbox polling |
| `AI_STUDIO_URL` | AI-assisted writing features |
| `RISK_SERVICE_URL` | Abuse-report intake |
| `IMAGEKIT_PRIVATE_KEY` / `IMAGEKIT_FOLDER` | Media uploads (folder `blog`) |
| `REDIS_*` | Optional Redis |
| `ENABLE_SWAGGER` / `SWAGGER_ADMIN_*` | Gated Swagger |

---

## 7. Local Development

```powershell
cd services\blog-service
dotnet restore BlogService.slnx
dotnet build BlogService.slnx
dotnet ef database update --project BlogService.Infrastructure --startup-project BlogService.API
cd BlogService.API
dotnet run
```

Smoke checks: `curl http://localhost:5290/api/v1/health`,
`curl http://localhost:5290/api/v1/health/ping`,
`curl http://localhost:5290/openapi/v1.json` (when `ENABLE_SWAGGER=true`).

---

## 8. Service Relations

- **auth-service** — source of truth for users; blog-service consumes `social.user.*`
  events to maintain `blog_members`.
- **activity-service** — polls `blog.*` outbox events into the user feed.
- **ai-studio** — AI-assisted writing/drafting features.
- **record-service** — aggregates author posts into the record's Blog tab
  (`BlogPostsService` via internal endpoints).
- **risk-service** — abuse reports from public blog actions.
- **project-service** — separate admin-curated showcase; not unified with user blogs.
