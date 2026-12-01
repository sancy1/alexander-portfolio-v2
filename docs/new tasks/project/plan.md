Projects Showcase — Professional Design & Implementation Plan
Scope: Admin-owned project showcase (/projects, /projects/{slug}) with admin CRUD, rich per-project detail content, and an in-platform interactive demo/test surface for visitors.
Stack decisions: API layer via ApiPilot; resilience (retry, circuit breaking, timeout, fallback) via Portfolio.Resilience.
Governing docs: Index.txt, extraction strategy, and Projects (Community Project Showcase) spec — source is ground truth.

0. Executive Summary
The current implementation is a single hardcoded template serving 11 projects. Every detail page renders identical weather-agent content regardless of slug. There is no admin CRUD, no DB schema, no demo execution layer, hardcoded/incorrect facet counts, and frontend-only icon/hue values. This plan converts that into a production-grade, admin-governed showcase platform with:

A real data layer (Postgres + typed contracts).

Admin-only CRUD (create/read/update/patch/delete) with draft→publish workflow.

A per-project interactive demo surface (the "weather conversation agent" example generalized) driven by a demo_config contract.

Faceted, server-driven filtering with correct counts.

Resilience and API orchestration via ApiPilot + Portfolio.Resilience.

Reasonable missing features called out (audit log, versioning, media library, related projects, analytics, SEO, accessibility, i18n).

Delivery shape: 6 phases → 15 sub-phases → 24 two-week sprints (~48 weeks). MVP shippable at end of Phase 3 (~Sprint 12); demo engine and hardening follow.

1. Design Principles & Non-Negotiables
Principle	Implication
Admin owns writes, visitors read	All mutations behind admin role + audit log. Public API read-only and cacheable.
Schema-first	Zod contracts are the API spec; generated types shared frontend/backend.
Content-as-data	Every detail-page section lives in a per-project content JSONB, versioned.
Demo is a first-class capability	demo_config is a typed union (embed | proxy_chat | iframe | none), not an afterthought.
Resilience by default	Every outbound call (demo proxy, media, AI) wrapped by Portfolio.Resilience policies.
ApiPilot owns the surface	Route definitions, validation, auth guards, OpenAPI generation, rate limits all in ApiPilot.
No silent mocks	Any remaining mock is flagged in code and in the gaps table.
2. Target Architecture
text
┌─────────────────────────────────────────────────────────────────┐
│  Frontend (TanStack Router)                                     │
│  /projects (listing)   /projects/$slug (detail)                 │
│  /admin/projects (CRUD)   /admin/projects/$id/edit (editor)     │
│  /admin/categories                                          │
└───────────────▲───────────────────────────────┬─────────────────┘
                │ typed SDK (generated)         │
┌───────────────┴───────────────────────────────▼─────────────────┐
│  ApiPilot API Gateway                                           │
│  - route registry, zod validation, auth guards (admin|public)   │
│  - OpenAPI 3.1 + client codegen                                 │
│  - rate limiting, request IDs, error envelope                   │
└───────────────▲───────────────────────────────┬─────────────────┘
                │                               │
┌───────────────┴──────────────┐  ┌─────────────▼─────────────────┐
│  Core Service (projects)     │  │  Demo Service                  │
│  - CRUD, facets, publish     │  │  - demo proxy/chat executor    │
│  - media refs, audit log     │  │  - per-project adapters        │
│  - versioning                │  │  - Portfolio.Resilience wraps  │
└───────────────▲──────────────┘  └─────────────▲─────────────────┘
                │                               │
┌───────────────┴───────────────────────────────┴─────────────────┐
│  PostgreSQL (Drizzle) + Object Storage (media)                  │
└─────────────────────────────────────────────────────────────────┘
Portfolio.Resilience governs: demo executor calls to external demo backends, media/CDN fetches, AI helper calls (e.g., "ask about this project"), and any listing/detail cache warmers. Policies: timeout → retry (jittered exponential) → circuit breaker → bulkhead → fallback (cached/stale or graceful degradation banner).

ApiPilot governs: route contracts, request/response validation, auth scopes (public:read, admin:write), pagination/filter parsing, OpenAPI doc, and client SDK generation consumed by the frontend.

3. Data Model (Target)
ts
// enums
type ProjectStatus = "draft" | "published" | "archived";
type ProjectTab    = "featured" | "personal" | "experimental";
type DemoType      = "none" | "embed" | "iframe" | "proxy_chat";

// core
type Project = {
  id: string;                 // uuid
  slug: string;               // unique, url-safe
  name: string;
  description: string;        // card short desc
  iconKey: string;            // maps to Lucide in FE
  hueFrom: string;            // e.g. "indigo-500"
  hueTo: string;              // e.g. "fuchsia-500"
  categoryId: string;         // FK
  tab: ProjectTab;
  isFeatured: boolean;        // canonical (drop duplicate `featured`)
  year: number;
  tags: string[];
  status: ProjectStatus;
  publishedAt: Date | null;
  createdAt: Date; updatedAt: Date;
  createdBy: string;          // admin user id
  sortOrder: number;
  content: ProjectContent;    // JSONB
  demo: DemoConfig;           // JSONB
  seo: ProjectSeo;
  version: number;            // optimistic concurrency
};

type ProjectContent = {
  badges: { label: string; tone: "green"|"blue"|"purple"|"neutral" }[];
  capabilities: { iconKey: string; label: string }[];
  howItWorks: { step: number; title: string; description: string }[];
  techStack: { name: string; iconKey?: string; category?: string }[];
  screenshots: { url: string; caption: string; alt: string }[];
  architecture: { diagramUrl?: string; nodes?: unknown[]; edges?: unknown[] } | null;
  useCases: { title: string; description: string }[];
};

type DemoConfig = {
  type: DemoType;
  title?: string;
  description?: string;
  // embed/iframe
  url?: string;                // must be https://
  // proxy_chat
  chat?: {
    placeholder: string;
    systemPrompt: string;      // guarded
    maxTurns: number;
    rateLimitPerSession: number;
    endpoint: string;          // internal demo adapter route
    allowedOrigins?: string[];// for iframe postMessage
  };
  // shared
  fallbackMessage?: string;    // shown when circuit open
};

type ProjectSeo = {
  title: string; description: string;
  ogImageUrl?: string; canonicalUrl?: string; keywords?: string[];
};
Facets computed server-side: { tabs, categories: [{id,name,count}], years: number[] } respecting all other filters (standard faceted search).

Tables: projects, project_categories, project_versions (snapshot JSONB + diff metadata), project_audit_log (actor, action, before/after), demo_sessions (session id, project, turns, rate counters), media_assets (object storage refs + usage).

4. API Surface (ApiPilot)
Public
text
GET  /projects?tab=&category=&year=&q=&sort=&page=&limit=6
     → { items, total, page, totalPages, facets }
GET  /projects/:slug
     → { project, prev, next, related }
GET  /projects/categories
POST /projects/:slug/demo/session        → { sessionId, expiresAt }
POST /projects/:slug/demo/query          → { reply, citations?, fallback? }
     (rate-limited, circuit-breakered, per-session)
Admin (admin:write scope)
text
GET    /admin/projects
POST   /admin/projects
GET    /admin/projects/:id
PUT    /admin/projects/:id               (full replace)
PATCH  /admin/projects/:id               (partial; optimistic via `version`)
DELETE /admin/projects/:id               (soft-delete → archived)
POST   /admin/projects/:id/publish
POST   /admin/projects/:id/unpublish
POST   /admin/projects/:id/preview       (draft token)
GET    /admin/projects/:id/versions
POST   /admin/projects/:id/versions/:v/restore
GET    /admin/projects/:id/audit

GET/POST/PATCH/DELETE /admin/projects/categories
POST   /admin/media/upload               (signed URL)
ApiPilot responsibilities: zod schemas per route (field lengths, https://-only URLs, max array sizes), auth middleware (public:read vs admin:write), error envelope { code, message, details, requestId }, OpenAPI generation, rate-limit config for demo endpoints, SDK codegen.

5. Resilience Plan (Portfolio.Resilience)
Call	Policy chain	Fallback
Demo proxy → external demo backend	timeout(8s) → retry(2, jitter) → circuit breaker → bulkhead(20)	cached last reply / fallbackMessage
AI "ask about project" (optional)	timeout(15s) → retry(1) → breaker	static FAQ text
Media/CDN fetch	timeout(3s) → retry(1)	placeholder asset
Facets cache warm	breaker + metrics	serve previous facets
Admin publish (DB tx)	timeout(5s), no retry (idempotency key)	surface error, no partial write
Resilience integration points: a resilience/ lib exports named policies (demoProxyPolicy, aiPolicy, mediaPolicy) registered once and consumed by services. Metrics/logs per policy for observability.

6. Phased Delivery Plan
Each sprint = 2 weeks. Roles assumed: 1 backend, 1 frontend, 1 full-stack/platform, QA shared.

Phase 1 — Foundation (Sprints 1–3)
1.1 Contracts & Schema

Sprint 1: Zod contracts (Project, ProjectContent, DemoConfig, ProjectSeo, enums), Drizzle schema + migrations, seed script converting the 11 hardcoded projects (map icon→iconKey, hue→hueFrom/To, cat→categoryId, tab→enum, featured→isFeatured).

Sprint 2: project_categories, project_versions, project_audit_log, demo_sessions, media_assets tables; indexes for facet queries; RLS/role checks.

1.2 ApiPilot & Resilience bootstrap

Sprint 2–3: ApiPilot route registry, auth scopes, error envelope, OpenAPI, SDK codegen; Portfolio.Resilience policies registered + metrics.

Sprint 3: Public read endpoints (GET /projects, GET /projects/:slug, GET /projects/categories) with correct faceted counts.

Exit: API serves real data with correct facets; frontend can consume generated SDK.

Phase 2 — Public Listing & Detail (Sprints 4–7)
2.1 Listing

Sprint 4: Wire /projects to API; server-side filter/sort/pagination; remove hardcoded counts; year list from facets; persistent sidebar collapse/resize (localStorage).

Sprint 5: Empty states, loading skeletons, error boundaries, SEO meta, accessibility pass (keyboard, aria on filters).

2.2 Detail (static content)

Sprint 6: Replace identical template with per-project content rendering: hero, badges, capabilities, how-it-works, tech stack, screenshots, architecture, use cases. Add scroll-spy + mobile section nav (horizontal chips).

Sprint 7: Prev/next + related-by-category; per-project SEO (og:image from screenshot, SoftwareApplication JSON-LD); remove "Coming soon" placeholders where content exists.

Exit: Detail page is genuinely per-project. MVP of public site complete.

Phase 3 — Admin CRUD (Sprints 8–12)
3.1 Admin API

Sprint 8: CRUD endpoints (POST/PUT/PATCH/DELETE), soft-delete, optimistic concurrency via version, audit log writes.

Sprint 9: Publish/unpublish workflow, draft preview tokens, version snapshots + restore.

3.2 Admin UI

Sprint 10: /admin/projects list + create form (all card fields, icon picker, gradient picker, category/tab/year).

Sprint 11: Detail content editor (sectioned forms for content JSONB, media upload via signed URL, drag-reorder arrays).

Sprint 12: Categories admin, publish controls, version history/restore UI, audit viewer.

Exit: Admin can fully create/read/update/patch/delete and publish projects with rich content. MVP+Admin complete.

Phase 4 — Interactive Demo Engine (Sprints 13–17)
4.1 Demo config & session

Sprint 13: DemoConfig editor in admin (type selector, URL validation, chat config with guarded system prompt, rate limits, fallback message).

Sprint 14: POST /demo/session + POST /demo/query in Demo Service; per-session rate limiting; Portfolio.Resilience wraps demo proxy.

4.2 Demo adapters

Sprint 15: proxy_chat adapter (generic) + weather-agent reference adapter (the example); embed/iframe renderers with postMessage allowlist.

Sprint 16: Frontend "Try It Yourself" wired to session/query; live chat UI with citations, streaming (optional), fallback banner when circuit open; turn limits surfaced.

Sprint 17: Multi-project demo hardening; load tests; abuse protection (captcha on session start if needed); demo analytics (session count, turns, fallback rate).

Exit: Visitors can actually test projects in-platform (weather conversation agent generalized).

Phase 5 — Hardening, Observability, Advanced Features (Sprints 18–21)
Sprint 18: Caching (facets, detail), CDN for media, stale-while-revalidate.

Sprint 19: Observability dashboards (ApiPilot metrics, Resilience policy metrics, demo session metrics), alerting.

Sprint 20: Search (Postgres FTS on name/desc/tags; optional Meilisearch later), related projects, backlinks to Community Record author.

Sprint 21: Accessibility audit (WCAG 2.1 AA), i18n scaffolding, security review (URL allowlists, SSRF guards on demo proxy, RLS verification).

Phase 6 — Launch & Iteration (Sprints 22–24)
Sprint 22: Data migration cutover, feature flags, rollback plan.

Sprint 23: QA regression, performance budgets (LCP/CLS/INP), load test at target RPS.

Sprint 24: Launch, post-launch monitoring, backlog grooming for v2 (personal member projects unification, related blog posts).

7. Sub-Phase / Sprint Matrix (Summary)
Phase	Sub-phase	Sprints
1 Foundation	1.1 Contracts/Schema, 1.2 ApiPilot+Resilience	1–3
2 Public	2.1 Listing, 2.2 Detail	4–7
3 Admin	3.1 Admin API, 3.2 Admin UI	8–12
4 Demo	4.1 Config/Session, 4.2 Adapters/FE	13–17
5 Hardening	Cache/Obs/Search/A11y/Sec	18–21
6 Launch	Migration/QA/Launch	22–24
8. Missing Features Added (Reasonable Additions)
Versioning + restore — admin can roll back content.

Audit log — who changed what/when (admin accountability).

Media library with signed uploads, usage tracking, alt text.

Draft preview tokens — share unpublished project with stakeholders.

Related projects (by category/tags) + prev/next from canonical order.

Author backlink to Community Record.

Demo analytics — sessions, turns, fallback rate, conversion to "contact".

Rate limiting + abuse protection on demo endpoints.

SSRF guard on demo proxy (allowlist, no internal IPs).

Search (FTS initially) + optional Meilisearch.

SEO — JSON-LD, og:image, canonical, sitemap entries.

Accessibility — scroll-spy nav keyboard support, mobile section chips, aria labels.

Observability — request IDs, policy metrics, dashboards.

Feature flags for demo engine rollout.

i18n scaffolding (content fields ready for locale variants later).

9. Risks & Mitigations
Risk	Mitigation
Demo proxy SSRF/abuse	Allowlist URLs, block internal IPs, rate limits, captcha on session start
Facet count semantics drift	Document faceted rules; contract tests
Content JSONB schema drift	Zod validation on write + versioned migrations of JSONB
Hardcoded seed mismatch (11 vs 24)	Seed real 11; recompute counts; remove fake numbers
Demo external dependency flakiness	Portfolio.Resilience fallbacks + clear UX banner
Admin editor complexity	Sectioned forms + preview pane; ship in slices per sprint 10–12
10. Definition of Done (per phase)
Contracts published + SDK regenerated.

ApiPilot routes documented in OpenAPI; auth scopes enforced.

Resilience policies attached where outbound calls exist; metrics visible.

Tests: unit (contracts), integration (API), e2e (public + admin + demo).

No mock/hardcoded data remains in shipped paths (or explicitly flagged).

Accessibility + SEO checks pass for public pages.

Audit log + versioning active for admin mutations.

11. Immediate Next Actions (Week 1)
Freeze the Zod contracts in this doc into features/contracts/projects.ts.

Stand up ApiPilot registry + first GET /projects route (reads seed).

Register Portfolio.Resilience policies (even if unused yet) so demo work has them ready.

Write seed migration from the 11 hardcoded projects.

Create features/projects.md per extraction strategy template.

Would you like me to now produce (a) the Zod contract files, (b) the ApiPilot route definitions, or (c) the Drizzle schema + migration as the first concrete artifacts?

please hope you only write for project and not others. the implemnatation plan is only for
Projects Showcase — Implementation Plan (Projects Feature Only)
Scope lock: This plan covers only the Projects feature — /projects (listing) and /projects/$projectId (detail/demo), plus the admin surface required to own them (/admin/projects, /admin/projects/categories). No Community Record, Activity, Settings, or Blog work is included except where a hard dependency exists (noted explicitly, not planned).
Libraries mandated: ApiPilot (API contract/route/gateway layer) and Portfolio.Resilience (timeout/retry/circuit-breaker/bulkhead/fallback).
Ground truth: the Projects feature doc. Every gap in §7 of that doc is addressed below.

0. What We Are Building (Projects Only)
Surface	URL	Owner	Behavior
Listing	/projects	public read	Filter (tab, category, year, search), sort, paginate (6/page), server-computed facets
Detail/Demo	/projects/$projectId	public read	Per-project content + interactive demo + prev/next + related
Admin list	/admin/projects	admin	List, create, archive
Admin editor	/admin/projects/$id/edit	admin	Full CRUD (PUT/PATCH/DELETE), publish, versions, audit
Admin categories	/admin/projects/categories	admin	CRUD categories (name, icon, sort_order)
Non-goals (explicit): member portfolio entries, blog cross-links, Activity events. If a project references them later, it is a separate feature plan.

1. Non-Negotiable Outcomes
Per-project content. Detail page must never render identical content across slugs. All sections come from a per-project content JSONB.

Admin owns writes. Create/Read/Update/Patch/Delete are admin-only. Visitors read.

Working demo. The "Try It Yourself" input has a real handler. Weather RAG is the reference adapter; the engine is generic.

Correct facets. Counts are computed server-side and respect faceted semantics.

Serializable storage. icon→iconKey, hue→hueFrom/hueTo, cat→categoryId, tab→enum, featured→isFeatured (canonical).

Resilience. Every outbound call (demo proxy, media) goes through Portfolio.Resilience.

ApiPilot is the contract. Zod schemas + OpenAPI + SDK codegen; no hand-rolled fetch contracts.

2. Data Model (Projects Only)
ts
type ProjectStatus = "draft" | "published" | "archived";
type ProjectTab    = "featured" | "personal" | "experimental";
type DemoType      = "none" | "embed" | "iframe" | "proxy_chat";

type Project = {
  id: string; slug: string; name: string; description: string;
  iconKey: string; hueFrom: string; hueTo: string;
  categoryId: string; tab: ProjectTab; isFeatured: boolean; year: number;
  tags: string[]; status: ProjectStatus;
  publishedAt: Date | null; createdAt: Date; updatedAt: Date;
  createdBy: string; sortOrder: number; version: number;
  content: ProjectContent; demo: DemoConfig; seo: ProjectSeo;
};

type ProjectContent = {
  badges: { label: string; tone: "green"|"blue"|"purple"|"neutral" }[];
  capabilities: { iconKey: string; label: string }[];
  howItWorks: { step: number; title: string; description: string }[];
  techStack: { name: string; iconKey?: string; category?: string }[];
  screenshots: { url: string; caption: string; alt: string }[];
  architecture: { diagramUrl?: string; nodes?: unknown[]; edges?: unknown[] } | null;
  useCases: { title: string; description: string }[];
};

type DemoConfig = {
  type: DemoType;
  title?: string; description?: string;
  url?: string; // embed/iframe, https:// only
  chat?: {
    placeholder: string; systemPrompt: string;
    maxTurns: number; rateLimitPerSession: number;
    endpoint: string; allowedOrigins?: string[];
  };
  fallbackMessage?: string;
};

type ProjectSeo = {
  title: string; description: string;
  ogImageUrl?: string; canonicalUrl?: string; keywords?: string[];
};
Tables: projects, project_categories, project_versions, project_audit_log, demo_sessions, media_assets.

Schema fixes from gap analysis:

isFeatured is canonical; tab is an enum (both stored, no derived duplication).

publishedAt/createdAt enable real "Latest" sort (replaces year-only).

version enables optimistic PATCH.

status gates public visibility (only published served publicly).

3. API Surface (ApiPilot)
Public (public:read)
text
GET /projects?tab=&category=&year=&q=&sort=&page=&limit=6
  → { items, total, page, totalPages, facets }
GET /projects/:slug
  → { project, prev, next, related }
GET /projects/categories
POST /projects/:slug/demo/session   → { sessionId, expiresAt }
POST /projects/:slug/demo/query     → { reply, citations?, fallback? }
Admin (admin:write)
text
GET    /admin/projects
POST   /admin/projects
GET    /admin/projects/:id
PUT    /admin/projects/:id        (full replace)
PATCH  /admin/projects/:id        (partial; If-Match version)
DELETE /admin/projects/:id        (soft-delete → archived)
POST   /admin/projects/:id/publish
POST   /admin/projects/:id/unpublish
POST   /admin/projects/:id/preview       (draft token)
GET    /admin/projects/:id/versions
POST   /admin/projects/:id/versions/:v/restore
GET    /admin/projects/:id/audit
GET/POST/PATCH/DELETE /admin/projects/categories
POST   /admin/media/upload
ApiPilot deliverables: Zod schemas per route (max lengths, https:// URLs, max array sizes), auth scopes, error envelope {code,message,details,requestId}, OpenAPI 3.1, generated client SDK, rate-limit config on demo routes.

4. Resilience Map (Portfolio.Resilience)
Outbound	Chain	Fallback
Demo proxy → external demo backend	timeout 8s → retry 2 (jitter) → breaker → bulkhead 20	demo.fallbackMessage / last cached reply
Media/CDN fetch	timeout 3s → retry 1	placeholder asset
Facet cache warm	breaker	serve prior facets
Admin publish (DB tx)	timeout 5s, idempotency key, no retry	surface error, no partial write
Policies registered once (resilience/policies.ts), consumed by Demo Service and media service. Metrics per policy for observability.

5. Phased Plan — Sub-phases & Sprints
2-week sprints. 6 phases, 15 sub-phases, 24 sprints (~48 weeks). Projects feature only.

Phase 1 — Foundation (Sprints 1–3)
1.1 Contracts & DB

S1: Zod contracts (Project, ProjectContent, DemoConfig, ProjectSeo, enums). Drizzle schema + migrations for all six tables.

S2: Seed migration converting the 11 hardcoded projects (icon→iconKey, hue→hueFrom/To, cat→categoryId, tab→enum, featured→isFeatured). Indexes for facets.

1.2 ApiPilot + Resilience bootstrap

S2: ApiPilot registry, scopes, error envelope, OpenAPI, SDK codegen.

S3: Portfolio.Resilience policies registered + metrics. Public read endpoints (GET /projects, GET /projects/:slug, GET /projects/categories) with correct faceted counts.

Exit: Real data served; facets correct; SDK consumable.

Phase 2 — Public Listing & Detail (Sprints 4–7)
2.1 Listing (/projects)

S4: Wire listing to API. Server-side filter/sort/paginate. Remove hardcoded counts. Year list from facets. Sidebar collapse/resize persisted (localStorage).

S5: Empty/loading/error states; SEO meta; a11y on filters (aria, keyboard).

2.2 Detail (/projects/$projectId)

S6: Replace identical template with per-project content render: hero, badges, capabilities, how-it-works, tech stack, screenshots, architecture, use cases. Scroll-spy + mobile section nav (horizontal chips — fixes the hidden-on-mobile gap).

S7: Prev/next + related-by-category. Per-project SEO (og:image, SoftwareApplication JSON-LD). Remove "Coming soon" panels where content exists.

Exit: Detail page is genuinely per-project. Public MVP.

Phase 3 — Admin CRUD (Sprints 8–12)
3.1 Admin API

S8: POST/PUT/PATCH/DELETE, soft-delete, optimistic concurrency (version), audit log writes.

S9: Publish/unpublish, draft preview tokens, version snapshots + restore.

3.2 Admin UI

S10: /admin/projects list + create form (card fields, icon picker, gradient picker, category/tab/year).

S11: Detail content editor (sectioned forms for content JSONB, media upload via signed URL, drag-reorder arrays).

S12: Categories admin, publish controls, version history/restore UI, audit viewer.

Exit: Admin can fully create/read/update/patch/delete and publish with rich per-project content.

Phase 4 — Interactive Demo Engine (Sprints 13–17)
4.1 Config & Session

S13: DemoConfig editor in admin (type selector, URL validation, chat config with guarded system prompt, rate limits, fallback).

S14: POST /demo/session + POST /demo/query in Demo Service. Per-session rate limiting. Portfolio.Resilience wraps proxy.

4.2 Adapters & Frontend

S15: proxy_chat generic adapter + weather-agent reference adapter; embed/iframe renderers with postMessage allowlist.

S16: "Try It Yourself" wired to session/query; chat UI with citations + streaming (optional); fallback banner on circuit-open; turn limits surfaced.

S17: Multi-project demo hardening; load tests; abuse protection (captcha on session start if needed); demo analytics (sessions, turns, fallback rate).

Exit: Visitors can test projects in-platform. Weather conversation agent is the reference implementation; engine is generic.

Phase 5 — Hardening (Sprints 18–21) — Projects only
S18: Caching (facets, detail), CDN for media, stale-while-revalidate.

S19: Observability dashboards (ApiPilot + Resilience + demo metrics), alerting.

S20: Postgres FTS search (name/desc/tags), related projects, canonical prev/next ordering.

S21: A11y audit (WCAG 2.1 AA), SSRF guard on demo proxy (allowlist, block internal IPs), security review.

Phase 6 — Launch (Sprints 22–24) — Projects only
S22: Data cutover, feature flags (demoEngine, adminCRUD), rollback plan.

S23: QA regression, performance budgets, load test.

S24: Launch + monitoring + v2 backlog (e.g., unifying with member portfolio — future, not planned here).

6. Sprint Matrix
Phase	Sub-phase	Sprints
1 Foundation	Contracts/DB · ApiPilot/Resilience	1–3
2 Public	Listing · Detail	4–7
3 Admin	Admin API · Admin UI	8–12
4 Demo	Config/Session · Adapters/FE	13–17
5 Hardening	Cache/Obs/Search/A11y/Sec	18–21
6 Launch	Cutover/QA/Launch	22–24
7. Gap Closure Map (from Projects doc §7)
Gap	Phase/Sprint	Fix
Identical detail content	P2/S6	Per-project content JSONB render
Try It Yourself non-functional	P4/S14–S16	Session + query endpoints; live chat UI
No admin CRUD	P3/S8–S12	Full CRUD + UI
Hardcoded/wrong counts	P1/S3	Server facets
Latest uses year only	P1/S1	publishedAt
icon/hue frontend-only	P1/S1	iconKey, hueFrom/To
No scroll-spy	P2/S6	Scroll-spy
Sidebar hidden on mobile	P2/S6	Mobile chips
Sidebar not persisted	P2/S4	localStorage
Screenshots/Arch/UseCases placeholders	P2/S6, P3/S11	Schema + editor + render
Categories hardcoded	P3/S12	Admin table + UI
Tab counts ignore filters	P1/S3	Faceted semantics
SEO thin	P2/S7	og:image, JSON-LD
Prev/Next array order	P1/S1, P2/S7	sortOrder + canonical order
No related/backlinks	P2/S7, P5/S20	Related-by-category
8. Added Features (Projects-Scoped, Missing but Reasonable)
Versioning + restore (P3/S9).

Audit log (P3/S8).

Media library with signed uploads + alt text (P3/S11).

Draft preview tokens (P3/S9).

Demo analytics (P4/S17).

Rate limiting + captcha on demo (P4/S14, S17).

SSRF guard on demo proxy (P5/S21).

FTS search (P5/S20).

Feature flags for demo + admin rollout (P6/S22).

Observability (P5/S19).

9. Definition of Done (Projects)
ApiPilot OpenAPI published; SDK regenerated; scopes enforced.

Resilience policies attached to all outbound calls; metrics visible.

No hardcoded counts, icons, hues, or demo content in shipped paths.

Admin can CRUD + publish; audit + versions active.

Demo works end-to-end for weather-agent reference and generic proxy_chat.

Public pages pass a11y + SEO checks.

Contract + integration + e2e tests green.