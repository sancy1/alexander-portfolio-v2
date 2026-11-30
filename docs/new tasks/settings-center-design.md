# Settings Center — Architecture Design & Implementation Plan

> Status: **DESIGN — not yet implemented**
> Prototype reference: `docs/new tasks/settings.md` (Lovable mock — UI/UX source of truth, §1–§7 preserved below)
> Last updated: 2026-11-30

---

## 0. Why This Document Exists

The prototype spec (below) describes **one page with 5 tabs** — but the real platform already has **settings scattered across at least 4 services**, and every new service will add more. This document designs a **Settings Center** that:

1. **Aggregates** per-service user settings behind one UI (`/account/settings`)
2. **Scales** — a new service registers its settings schema and appears automatically
3. **Covers static/frontend settings** (theme, colors, density, locale) that have no backend service
4. **Is measurable** — every phase has acceptance criteria

---

## 1. What Exists Today (audit of current state)

| Settings surface | Where | Shape | Verdict |
|---|---|---|---|
| Notification preferences | `notification-service` → `notification.user_notification_preferences` | Rich: channels (in-app/email/push/SMS/webhook), muted services/types/priorities, quiet hours, digest, auto-delete, UI prefs (page size, sort, group-by) | ✅ Most complete — already production-grade |
| AI studio settings | `ai-studio` → `ai_studio.user_ai_settings` + `generation_rules` | Model prefs, feature toggles, budgets, retention, fallback policy, named generation rules, style profile opt-out | ✅ Rich — per-user JSONB-ish columns |
| Profile / identity | `auth-service` → `social_users` (full_name, headline, bio, location, website, social_links, username, contact_email, is_available, avatar) | Profile fields + soft-delete/restore | ⚠️ No visibility flags, no notification email prefs |
| Sessions / security | `auth-service` → token blacklist + JWT | Logout blacklists token; no session list, no 2FA, no password change endpoint | ❌ Missing |
| Billing / plans | None | — | ❌ Not started |
| Integrations (OAuth connects) | None | — | ❌ Not started |
| Theme / appearance | None (frontend only, not persisted) | — | ❌ Missing |
| Per-service misc | `record-service`, `blog-service`, `activity-service`, `risk-service`, `landing-page-service` | No user-facing settings found | ➖ Nothing yet — will grow |

**Conclusion:** Settings are **fragmented across services with no aggregation layer**. The Settings Center is a **federation pattern**: each service owns its settings schema + endpoints; a thin aggregator (or the frontend BFF) composes them into one UI. Do NOT build a central settings database — that would duplicate state and create sync bugs.

---

## 2. Architecture: Federated Settings

### 2.0 Architecture decisions (explicit)

| Decision | Choice | Rationale |
|---|---|---|
| Standalone `settings-service`? | **No** | A dedicated service would own no domain data — it would just proxy other services' settings, adding a hop and a failure point for zero benefit. Settings are domain data; they belong to the service that owns the domain. |
| Where do UI prefs live? | **auth-service** (`auth.user_ui_prefs`) | Auth already owns the user identity record; theme/locale/density are identity-adjacent. One table, no new service. Extract later only if it grows (per-service UI overrides, dashboard layouts). |
| Inter-service communication | **API only** | No service reads another service's tables. Each service exposes its own REST endpoints; the frontend calls them directly with the user's JWT. Cross-service needs (e.g. GDPR export aggregating all data) go through each service's own API, never shared DB access. |
| Shared settings database? | **No** | No central settings store. Each service persists its own settings in its own schema (`notification.user_notification_preferences`, `ai_studio.user_ai_settings`, `auth.user_ui_prefs`, etc.). |
| New service onboarding | **Registry entry + service endpoints** | A new service implements `GET/PUT /api/v1/{service}/preferences` (or domain-specific settings endpoints) and adds a `SettingsTab` to the frontend registry. No changes to other services. |

```
┌─────────────────────────────────────────────────────────────────┐
│ Frontend: /account/settings                                      │
│  ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌────────┐ │
│  │ Profile  │ │ Prefs    │ │ Security │ │ Integr.  │ │Billing │ │
│  │ (auth)   │ │(notif+AI)│ │ (auth)   │ │ (auth)   │ │(future)│ │
│  └────┬─────┘ └────┬─────┘ └────┬─────┘ └────┬─────┘ └───┬────┘ │
│       │            │            │            │           │      │
│  ┌────▼────────────▼────────────▼────────────▼───────────▼────┐ │
│  │ Settings Registry (frontend) — service → tab → fields map  │ │
│  └────────────────────────────────────────────────────────────┘ │
└─────────────────────────────────────────────────────────────────┘
        │                │                │                │
        ▼                ▼                ▼                ▼
  auth-service    notification-svc   ai-studio        future services
  /api/v1/auth/   /api/v1/preferences /api/v1/ai/      (register schema)
  users/profile   (exists)           settings (exists)
```

### 2.1 Core principle: service-owned schemas, frontend-composed UI

- **Each service owns its settings schema** (DB columns, validation, business rules). The Settings Center never writes to another service's tables.
- **A frontend Settings Registry** maps `service → tab → field definitions` (label, type, endpoint, validation). Adding a service = adding a registry entry + the service's own endpoints.
- **No central settings DB.** The only shared store is a small `user_ui_prefs` table (theme, locale, density) — see §4.

### 2.2 Settings Registry (frontend contract)

```typescript
// src/lib/settings/registry.ts
interface SettingField {
  key: string;                    // e.g. "quietHoursEnabled"
  label: string;
  type: "toggle" | "text" | "email" | "select" | "time" | "number" | "color" | "textarea";
  endpoint: { method: "GET" | "PUT" | "PATCH" | "POST" | "DELETE"; path: string };
  service: string;                // "notification-service" | "ai-studio" | "auth-service" | ...
  section: string;                // "notifications" | "ai" | "profile" | ...
  validation?: { min?: number; max?: number; pattern?: string; options?: string[] };
  visibility?: (ctx: UserContext) => boolean;  // e.g. hide SMS if no phone
}

interface SettingsTab {
  id: string;                     // "profile" | "preferences" | "security" | "integrations" | "billing" | "appearance" | "ai" | ...
  label: string;
  icon: string;
  fields: SettingField[];
  service: string;                // primary owning service (for grouping)
}
```

The registry is **the single source of truth** for what the Settings UI renders. A new service adds:
1. Its own settings endpoints (service-owned)
2. A `SettingsTab` entry in the registry
3. (Optional) a badge in the Account sidebar if it needs one

---

## 3. Per-Service Settings Inventory (what each service must expose)

### 3.1 auth-service — Profile, Security, Sessions, Integrations, Billing

**Existing:** `GET/PUT /api/v1/auth/users/profile`, `GET/PUT /api/v1/auth/users/public-profile`, `POST /api/v1/auth/users/avatar`, `DELETE /api/v1/auth/users/account`, `POST /api/v1/auth/users/account/restore`, `GET /api/v1/auth/users/account/status`, `POST /api/v1/auth/logout`.

**Missing (to build):**

| Endpoint | Purpose | Notes |
|---|---|---|
| `GET /api/v1/auth/users/sessions` | List active sessions (device, IP, last_seen, current) | Requires session tracking table — JWT is stateless today; add `auth.user_sessions` or use token blacklist + login events |
| `DELETE /api/v1/auth/users/sessions/:id` | Revoke one session | Blacklist that session's token |
| `POST /api/v1/auth/users/sessions/revoke-others` | Sign out everywhere except current | Bulk blacklist |
| `POST /api/v1/auth/users/password` | Change password | Verify current, validate strength, update hash |
| `GET/POST/DELETE /api/v1/auth/users/2fa` | TOTP enrollment, verify, disable | QR provisioning; store secret encrypted |
| `GET /api/v1/auth/users/visibility` | Get `public_profile`, `show_activity` flags | Add columns to `social_users` |
| `PUT /api/v1/auth/users/visibility` | Update visibility flags | Gates `/u/:username` and activity feed |
| `GET /api/v1/auth/users/integrations` | List connected OAuth apps | New `auth.user_integrations` table |
| `POST /api/v1/auth/users/integrations/:provider/connect` | OAuth connect flow | GitHub, X, LinkedIn, Google |
| `DELETE /api/v1/auth/users/integrations/:provider` | Disconnect | Revoke token, delete row |
| `GET /api/v1/auth/users/billing` | Plan, price, renews_at, invoices | Future — Stripe integration |
| `POST /api/v1/auth/users/billing/change-plan` | Change plan | Future |
| `POST /api/v1/auth/users/billing/cancel` | Cancel at period end | Future |
| `GET /api/v1/auth/users/export` | GDPR data export | Aggregate from all services |

### 3.2 notification-service — Notification Preferences (exists, needs UI wiring)

**Existing:** `GET/PUT /api/v1/preferences`, `PATCH /api/v1/preferences/mute/service`, `PATCH /api/v1/preferences/unmute/service`, `PATCH /api/v1/preferences/mute/type`, `PATCH /api/v1/preferences/quiet-hours`, `PATCH /api/v1/preferences/digest`.

**Schema already covers:** channels (in-app/email/push/SMS/webhook), muted services/types/priorities, quiet hours (start/end/timezone), digest (enabled/frequency/time), auto-delete, auto-archive, email batching, push sound/badge, default page size, sort order, group by service, unsubscribe.

**Gaps to close:**
- No per-notification-type channel matrix (e.g. "comments → email only, not push") — add `notification_type_channels` JSONB or a join table
- No per-service mute UI grouping (muted_services is a flat list — UI should group by service)
- `SMSEnabled`/`WebhookEnabled` exist but no phone/webhook URL validation endpoint

### 3.3 ai-studio — AI Settings (exists, needs UI wiring)

**Existing:** `GET/PATCH /api/v1/ai/settings`, `GET/PUT/DELETE /api/v1/ai/settings/rules`, `GET /api/v1/ai/style-profile`, `POST /api/v1/ai/style-profile/opt-out`, `DELETE /api/v1/ai/style-profile`.

**Schema covers:** primary/secondary/fallback/image model, preferred provider, duplicate prevention, internal linking, auto-publish, require image, continuous learning, allow platform fallback, budgets (JSONB), retention days, fallback policy, generation rules (prompt prefix/suffix/param override/model preference), style profile.

**Gaps to close:**
- No UI for generation rules (currently API-only)
- No budget visualization (budgets is a JSONB blob — needs a structured editor)
- No model catalog endpoint (frontend needs list of available models/providers to populate dropdowns)

### 3.4 record-service — Reading/Record Preferences (future)

**To build:**
- `GET/PUT /api/v1/record/preferences` — default section, sort order, show read status, export format
- `GET/PUT /api/v1/record/privacy` — public record visibility, show reading history

### 3.5 blog-service — Writing Preferences (future)

**To build:**
- `GET/PUT /api/v1/blog/preferences` — default visibility (draft/public), auto-save interval, editor theme, word count target, SEO defaults
- `GET/PUT /api/v1/blog/notifications` — new comment, new follower, post published

### 3.6 activity-service — Activity Feed Preferences (future)

**To build:**
- `GET/PUT /api/v1/activity/preferences` — feed density, show categories filter, retention display

### 3.7 risk-service — Trust & Safety Preferences (future)

**To build:**
- `GET/PUT /api/v1/risk/preferences` — report sensitivity, block list management

### 3.8 landing-page-service — No user settings (public site)

➖ Skip — no authenticated user surface.

---

## 4. Static / Frontend Settings (no backend service)

These live in a **new `user_ui_prefs` table** (or localStorage + sync) — they are cross-cutting and not owned by any service.

| Setting | Type | Options | Storage |
|---|---|---|---|
| Theme | select | `light` \| `dark` \| `system` | `user_ui_prefs.theme` + `localStorage` for instant apply |
| Color accent | color | hex or preset palette | `user_ui_prefs.accent_color` |
| Density | select | `compact` \| `comfortable` \| `spacious` | `user_ui_prefs.density` |
| Font size | select | `small` \| `medium` \| `large` | `user_ui_prefs.font_size` |
| Reduce motion | toggle | bool | `user_ui_prefs.reduce_motion` |
| Language | select | `en` \| `fr` \| `es` \| ... | `user_ui_prefs.locale` |
| Timezone display | select | IANA tz list | `user_ui_prefs.timezone` |
| Date format | select | `ISO` \| `US` \| `EU` \| `relative` | `user_ui_prefs.date_format` |
| Sidebar collapsed | toggle | bool | `localStorage` only (device-specific) |
| Keyboard shortcuts | toggle | bool | `user_ui_prefs.keyboard_shortcuts` |

**Where stored:** `auth.user_ui_prefs` table in **auth-service** (user_id PK, JSONB prefs, updated_at) — see §2.0 decision table. No standalone settings-service; auth-service owns the user identity record and this is identity-adjacent data. Endpoints: `GET/PUT /api/v1/auth/users/ui-prefs`.

**Frontend libraries:**
- `next-themes` (or equivalent) for theme switching with SSR-safe hydration
- `@radix-ui/react-select` / `react-aria` for accessible selects
- `cmdk` for command-palette-driven settings search
- `zod` for client-side validation matching backend schemas
- `react-hook-form` + `@hookform/resolvers/zod` for form state
- `sonner` for toast notifications on save
- `lucide-react` for icons

---

## 5. Frontend Page Structure

```
/account/settings
├── Header: "Settings" + [View public profile] [Save changes]
├── Tab pills (dynamic from registry):
│   ├── Profile          → auth-service fields + avatar + visibility
│   ├── Preferences      → notification-service + ai-studio + record/blog (future)
│   ├── Security         → auth-service (password, 2FA, sessions)
│   ├── Integrations     → auth-service (OAuth connects)
│   ├── Appearance       → user_ui_prefs (theme, colors, density, font)
│   ├── AI Studio        → ai-studio (models, rules, budgets, style)
│   ├── Notifications    → notification-service (channels, mutes, quiet hours, digest)
│   ├── Billing          → auth-service (future — plan, invoices, payment)
│   └── Danger Zone      → auth-service (delete account, export data, sign out all)
└── Each tab: service-grouped cards with real endpoints, loading/error states
```

**Key UX rules:**
- **Save per section**, not one global save — each card has its own save button with optimistic UI + rollback on error
- **Dirty state tracking** — unsaved changes indicator per card
- **Service health indicator** — if a service is down, show "unavailable" badge on its cards (graceful degradation)
- **Settings search** — `cmdk` command palette to jump to any setting by name
- **Keyboard shortcuts** — `g s` to go to settings, `?` for help

---

## 6. Backend Implementation Plan

### Phase 0 — Foundation (auth-service)

| Task | Effort | Acceptance |
|---|---|---|
| Add `public_profile`, `show_activity` columns to `social_users` | 2h | Migration runs, flags default true |
| Add `GET/PUT /api/v1/auth/users/visibility` | 3h | Returns/updates flags, JWT-gated |
| Add `auth.user_sessions` table + session tracking on login | 4h | Login creates session row; `GET /sessions` lists them |
| Add `GET/DELETE /api/v1/auth/users/sessions` endpoints | 4h | List + revoke work; current session marked |
| Add `POST /api/v1/auth/users/sessions/revoke-others` | 2h | Blacklists all except current |
| Add `user_ui_prefs` table + `GET/PUT /api/v1/auth/users/ui-prefs` | 3h | Theme/locale/density persist |

### Phase 1 — Security & Profile completion (auth-service)

| Task | Effort | Acceptance |
|---|---|---|
| `POST /api/v1/auth/users/password` — change password | 4h | Verifies current, validates strength, updates hash, blacklists other sessions |
| TOTP 2FA: `GET /2fa/setup` (QR), `POST /2fa/verify`, `DELETE /2fa` | 8h | Enrollment flow works; login challenges when enabled |
| `GET /api/v1/auth/users/export` — GDPR export | 6h | Returns all user data as JSON download |
| Username change strategy (redirect map or warning) | 4h | Old `/u/:old` redirects or warns |

### Phase 2 — Integrations & Billing (auth-service)

| Task | Effort | Acceptance |
|---|---|---|
| `auth.user_integrations` table + CRUD endpoints | 6h | Connect/disconnect/list works |
| GitHub OAuth connect (reuse existing OAuth flow) | 4h | Stores token, scopes, account info |
| X/Twitter OAuth connect | 4h | Same pattern |
| LinkedIn OAuth connect | 4h | Same pattern |
| RSS feed endpoint `/u/:username/feed.xml` | 3h | Generates valid RSS from published posts |
| Billing: Stripe integration (plan, invoices, payment method) | 16h | Checkout, webhook, invoice list work |

### Phase 3 — Notification preferences UI wiring (notification-service + frontend)

| Task | Effort | Acceptance |
|---|---|---|
| Frontend registry entry for notification-service | 4h | All existing endpoints mapped to UI fields |
| Per-type channel matrix UI | 6h | Users can set email/push/in-app per notification type |
| Quiet hours UI (time pickers + timezone) | 3h | Saves correctly, respects timezone |
| Digest settings UI | 2h | Frequency/time pickers work |
| Mute management UI (grouped by service) | 4h | Muted services/types/priorities editable |

### Phase 4 — AI Studio settings UI wiring (ai-studio + frontend)

| Task | Effort | Acceptance |
|---|---|---|
| Frontend registry entry for ai-studio | 4h | All existing endpoints mapped |
| Model/provider dropdowns (needs catalog endpoint) | 4h | `GET /api/v1/ai/models` returns available models |
| Generation rules editor | 6h | CRUD for prompt prefix/suffix/param override/model preference |
| Budgets editor (structured JSONB form) | 4h | Per-model/per-day budget limits editable |
| Style profile UI (view/reset/opt-out) | 3h | Shows learned style, allows reset |

### Phase 5 — Appearance & UI prefs (auth-service + frontend)

| Task | Effort | Acceptance |
|---|---|---|
| `user_ui_prefs` table + endpoints (Phase 0) | — | Done in Phase 0 |
| Theme switcher (light/dark/system) | 4h | `next-themes` integration, persists to backend |
| Accent color picker | 3h | CSS variable injection, persists |
| Density/font-size controls | 3h | Tailwind class switching, persists |
| Locale selector | 2h | i18n framework integration (future) |
| Reduce motion toggle | 1h | Respects `prefers-reduced-motion` |

### Phase 6 — Future service onboarding (repeatable pattern)

When a new service is added:
1. Service exposes `GET/PUT /api/v1/{service}/preferences` (or domain-specific settings endpoints)
2. Frontend adds a `SettingsTab` entry to the registry
3. Service appears in Settings UI automatically
4. (Optional) Service emits `settings.changed` event for audit/analytics

**This is the scalability contract** — no central settings service needed.

---

## 7. Data Model Summary

| Table | Service | Schema | Purpose |
|---|---|---|---|
| `social_users` | auth-service | `auth` | Profile fields + `public_profile`, `show_activity` (new columns) |
| `user_sessions` | auth-service | `auth` | Active session tracking (new) |
| `user_integrations` | auth-service | `auth` | OAuth connections (new) |
| `user_ui_prefs` | auth-service | `auth` | Theme, locale, density, font (new) |
| `user_notification_preferences` | notification-service | `notification` | Exists — rich prefs |
| `user_ai_settings` | ai-studio | `ai_studio` | Exists — model/feature/budget prefs |
| `generation_rules` | ai-studio | `ai_studio` | Exists — named prompt/param rules |
| `user_billing` | auth-service | `auth` | Plan, invoices, payment method (future) |

---

## 8. API Contract (aggregated view)

The frontend calls **service endpoints directly** (no BFF aggregation needed for v1). The registry knows which service owns which field.

```
# Profile & Identity (auth-service)
GET  /api/v1/auth/users/profile
PUT  /api/v1/auth/users/profile
PUT  /api/v1/auth/users/public-profile
POST /api/v1/auth/users/avatar
GET  /api/v1/auth/users/visibility
PUT  /api/v1/auth/users/visibility

# Security (auth-service)
POST /api/v1/auth/users/password
GET  /api/v1/auth/users/sessions
DELETE /api/v1/auth/users/sessions/:id
POST /api/v1/auth/users/sessions/revoke-others
GET  /api/v1/auth/users/2fa
POST /api/v1/auth/users/2fa/setup
POST /api/v1/auth/users/2fa/verify
DELETE /api/v1/auth/users/2fa

# Notifications (notification-service)
GET  /api/v1/preferences
PUT  /api/v1/preferences
PATCH /api/v1/preferences/mute/service
PATCH /api/v1/preferences/unmute/service
PATCH /api/v1/preferences/mute/type
PATCH /api/v1/preferences/quiet-hours
PATCH /api/v1/preferences/digest

# AI Studio (ai-studio)
GET  /api/v1/ai/settings
PATCH /api/v1/ai/settings
GET  /api/v1/ai/settings/rules
PUT  /api/v1/ai/settings/rules/{name}
DELETE /api/v1/ai/settings/rules/{rule_id}
GET  /api/v1/ai/style-profile
POST /api/v1/ai/style-profile/opt-out
DELETE /api/v1/ai/style-profile
GET  /api/v1/ai/models          # NEW — model catalog for dropdowns

# UI Prefs (auth-service)
GET  /api/v1/auth/users/ui-prefs
PUT  /api/v1/auth/users/ui-prefs

# Integrations (auth-service)
GET  /api/v1/auth/users/integrations
POST /api/v1/auth/users/integrations/:provider/connect
DELETE /api/v1/auth/users/integrations/:provider

# Billing (auth-service — future)
GET  /api/v1/auth/users/billing
POST /api/v1/auth/users/billing/change-plan
POST /api/v1/auth/users/billing/cancel
GET  /api/v1/auth/users/billing/payment-method
POST /api/v1/auth/users/billing/setup-intent

# Danger Zone (auth-service)
GET  /api/v1/auth/users/export
DELETE /api/v1/auth/users/account
POST /api/v1/auth/users/account/restore
GET  /api/v1/auth/users/account/status
```

---

## 9. Security Considerations

| Concern | Mitigation |
|---|---|
| Settings endpoints are JWT-gated | All `GET/PUT/PATCH/DELETE` require `Authorization: Bearer` |
| No cross-user access | Every endpoint derives `user_id` from JWT claims — never from request body |
| Password change | Requires current password; blacklists other sessions on success |
| 2FA secrets | Stored encrypted (AES-256-GCM with key from env); never returned in API responses |
| Integration tokens | Stored encrypted; only last4/scopes returned to frontend |
| UI prefs | No sensitive data — theme/locale only; still JWT-gated for consistency |
| Rate limiting | Settings endpoints get standard rate limits (120/min per-user) |
| Audit logging | `settings.changed` events emitted to outbox for security audit trail |
| GDPR export | `GET /users/export` aggregates all user data across services |
| Account deletion | Soft-delete 30 days reversible, then hard-delete; cascades to all services via events |

---

## 10. Success Metrics (measurable)

| Metric | Target | How to measure |
|---|---|---|
| Settings coverage | 100% of user-facing preferences editable via UI | Audit: every service settings endpoint has a UI field |
| Time to add new service settings | < 2 hours | Registry entry + service endpoints only |
| Settings save success rate | > 99.5% | Frontend analytics on save events |
| Settings page load time | < 1.5s p95 | Frontend performance monitoring |
| Settings search usage | > 20% of sessions | `cmdk` palette open events |
| Theme persistence | 100% across sessions | `user_ui_prefs` sync verification |
| Notification preference accuracy | 100% — muted services/types actually mute | Integration test: mute → trigger event → verify no notification |
| AI settings accuracy | 100% — model prefs actually route generations | Integration test: set primary_model → generate → verify model used |
| Security settings coverage | Password, 2FA, sessions all functional | E2E test suite |
| GDPR export completeness | All user data included | Audit export vs. DB rows |

---

## 11. Libraries

| Layer | Library | Purpose |
|---|---|---|
| Frontend | `next-themes` | Theme switching (light/dark/system) with SSR hydration |
| Frontend | `react-hook-form` + `@hookform/resolvers/zod` | Form state + validation |
| Frontend | `zod` | Schema validation (shared with backend contracts) |
| Frontend | `cmdk` | Command palette for settings search |
| Frontend | `sonner` | Toast notifications |
| Frontend | `lucide-react` | Icons |
| Frontend | `@radix-ui/react-select` | Accessible select components |
| Frontend | `@radix-ui/react-switch` | Toggle switches |
| Frontend | `@radix-ui/react-dialog` | Modal dialogs (2FA setup, delete confirm) |
| Frontend | `react-colorful` | Color picker for accent color |
| Frontend | `date-fns` | Date/time formatting for digest/quiet hours |
| Frontend | `i18next` + `react-i18next` | Internationalization (future) |
| Backend (.NET) | `Otp.NET` | TOTP 2FA generation/verification |
| Backend (.NET) | `QRCoder` | QR code generation for 2FA enrollment |
| Backend (.NET) | `Stripe.net` | Billing integration (future) |
| Backend (Python) | `pyotp` | TOTP for ai-studio if needed |
| Backend (Go) | `github.com/pquerna/otp` | TOTP for notification-service if needed |

---

## 12. Implementation Order (recommended)

1. **Phase 0** — auth-service foundation (visibility flags, sessions, ui-prefs)
2. **Phase 5** — Appearance settings (quick win, high visibility)
3. **Phase 3** — Notification preferences UI (existing backend, just wire UI)
4. **Phase 4** — AI Studio settings UI (existing backend, just wire UI)
5. **Phase 1** — Security (password, 2FA, sessions UI)
6. **Phase 2** — Integrations & Billing (largest effort, can be parallelized)
7. **Phase 6** — Onboard remaining services as they grow

---

## 13. Original Prototype Spec (preserved for reference)

> The following is the original Lovable prototype analysis — kept for UI/UX reference. The architecture above supersedes it where they conflict.

### 13.1 What This Feature Is For

Settings is where the member controls **who they are** (profile), **what reaches them** (notification preferences), **how they sign in** (security), **what connects to their account** (integrations), and **what they pay for** (billing). It is the control panel that feeds every other feature — the profile fields here are the same identity shown on the public Community Record, the notification toggles gate the Activity/Notifications feeds, and the billing plan gates AI studio credits.

### 13.2 Page Layout

```
┌─────────────────────────────────────────────────────────────┐
│ Account sidebar (shared shell)                              │
├─────────────────────────────────────────────────────────────┤
│ Header: "Account" eyebrow + "Settings" H1 + subtitle        │
│         [👁 View public profile] [💾 Save changes]           │
│                                                             │
│ Tab pills: Profile │ Preferences │ Security │ Integrations │ │
│            Billing                                             │
│                                                             │
│ ┌─ Tab content ───────────────────────────────────────────┐ │
│ │ Profile:     2-col grid — form card + photo/visibility  │ │
│ │ Preferences: email & notification toggles card          │ │
│ │ Security:    2-col — password card + 2FA/sessions        │ │
│ │ Integrations: 2×2 grid of connectable apps               │ │
│ │ Billing:     2-col — plan card + payment method          │ │
│ └──────────────────────────────────────────────────────────┘ │
└─────────────────────────────────────────────────────────────┘
```

- Tabs are pill buttons; active tab gets primary border/background. Single-select, client state (`useState`), default "Profile".
- Header actions: **"View public profile"** (Eye icon) → `/u/{username}` using the current `form.username` value; **"Save changes"** → toast "Changes saved" (currently a no-op demo — needs real persistence).
- SEO meta: "Account Settings — DevPortfolio", description covering profile/preferences/security/integrations/billing.

### 13.3 Tab-by-Tab Feature Breakdown

#### 13.3.1 Tab: Profile

Two-column layout (1.5fr form + 0.5fr side cards on xl).

**"Profile details" card (left)** — form fields in a 2-col grid (stack on mobile):

| Field | ID | Type | Current value | Validation/Notes |
|---|---|---|---|---|
| Full name | `name` | text | "Alex Johnson" | required-ish |
| Username | `username` | text | "alexbuilds" | **URL slug** — changing it changes the public profile URL `/u/{username}`; needs uniqueness check + redirect strategy |
| Email | `email` | email | "alex@devportfolio.dev" | email format |
| Headline | `role` | text | "Software Engineer · Technical Writer" | maps to profile `headline` |
| Location | `location` | text | "Lagos, Nigeria" | |
| Website | `website` | text (url) | "https://alexbuilds.dev" | HTTPS validation (matches profile rule) |
| Bio | `bio` | textarea, 4 rows | paragraph | **live character counter "{n}/280 characters"** — note: profile bio allows 5000, settings caps display at 280 (inconsistent — decide limit) |
| GitHub | `github` | text | "alexbuilds" | handle only (no URL prefix) |
| X / Twitter | `twitter` | text | "alexbuilds" | handle only |
| LinkedIn | `linkedin` | text | "alex-johnson" | handle only |

- "Save profile" button (Save icon) → toast.

**Backend:** `GET/PUT /account/profile` — fields map to `profiles` table columns. Social handles need storage (see Community Record gap — they're not yet in `MemberProfile`).

**"Profile photo" card (right)**
- Current photo: `hero-portrait.jpg` asset, 80×80 rounded, primary ring.
- "Upload new" button → toast "Photo picker is a demo in this preview" (**not implemented**).
- Hint: "PNG or JPG, up to 4 MB."

**Backend:** `POST /account/avatar` — multipart upload, 4MB limit, PNG/JPG, store to `profiles.avatar_url`. Currently hardcoded image.

**"Visibility" card (right)** — two toggle switches:

| Toggle | Key | Label | Hint | Effect |
|---|---|---|---|---|
| `publicProfile` | Public profile | "Anyone can view your profile page" | ON | Controls whether `/u/{username}` is publicly accessible — needs backend enforcement (private profiles → 404 or login wall) |
| `showActivity` | Show activity | "Display recent reads and posts publicly" | ON | Controls whether activity/reading history is visible to others — ties to Activity Center privacy |

**Backend:** `profiles.public_profile` bool, `profiles.show_activity` bool. Public profile loader must check `publicProfile` before serving.

#### 13.3.2 Tab: Preferences

Single "Email & notifications" card — 4 toggle rows, each in a bordered sub-card:

| Toggle | Key | Label | Hint (what triggers the email) |
|---|---|---|---|
| `digest` | Weekly digest | "A Monday summary of top articles in your topics" | weekly email |
| `comments` | Comment replies | "When someone replies to your comment" | comment notifications |
| `mentions` | Mentions | "When someone mentions @{username}" | @-mention notifications (dynamic username interpolation) |
| `product` | Product updates | "Occasional news about new features" | marketing/product email |

- "Save preferences" button → toast.

**Backend:** `GET/PUT /account/notification-preferences` — JSONB prefs object. These gate email sending AND possibly in-app notification creation. Note overlap: in-app notification toggles may also belong here (currently only email prefs shown — **gap**: no in-app notification channel toggles).

#### 13.3.3 Tab: Security

Two-column grid.

**"Password" card (left)**

| Field | ID | Type | Notes |
|---|---|---|---|
| Current password | `cur` | password | placeholder "••••••••" |
| New password | `new` | password | |
| Confirm new password | `conf` | password | must match `new` |

- "Update password" button (Shield icon) → toast "Password updated" (**demo — no real change**).

**Backend:** `POST /account/password` — verify current, validate strength, update hash. Needs Supabase Auth `updateUser`.

**"Two-factor authentication" card (right, top)**
- "Authenticator app" label + hint "Adds a one-time code at sign-in."
- Switch, `defaultChecked` (ON) → toast on toggle "Two-factor enabled/disabled" (**demo**).

**Backend:** TOTP 2FA setup — requires QR provisioning flow (Supabase Auth MFA supports this). Currently just a toggle with no enrollment.

**"Active sessions" card (right, bottom)** — list of 3 session rows: device label + recency + "Sign out" button:

| Device | When | Action |
|---|---|---|
| MacBook Pro · Lagos | "Current session" | Sign out (should probably be disabled or "this device") |
| iPhone 15 · Lagos | "2 hours ago" | Sign out |
| Chrome · Abuja | "3 days ago" | Sign out |

- Each row: bordered card, device name (medium), timestamp (muted), ghost "Sign out" button → toast "Session signed out" (**demo**).

**Backend:** `GET /account/sessions` → `[{id, device, location, last_seen, current}]`; `DELETE /account/sessions/:id` or `POST /account/sessions/revoke`. Supabase Auth has session management APIs.

#### 13.3.4 Tab: Integrations

"Connected apps" card — 2×2 grid of integration cards:

| App | Icon | Description | Default state | Button behavior |
|---|---|---|---|---|
| GitHub | Github | "Sync repositories into project cards" | Connected (true) | "✓ Connected" outline → click toasts "Disconnected" |
| X / Twitter | Twitter | "Auto-share new published articles" | Connected (true) | same toggle |
| LinkedIn | Linkedin | "Cross-post long-form pieces" | Not connected (false) | "🔌 Connect" → toast "Connected" |
| Personal site | Globe | "Publish an RSS feed to your domain" | Not connected (false) | same |

Each card: icon chip, name, description, Connect/Connected button.

**Backend:** `GET /account/integrations` → `[{provider, connected, scopes}]`; `POST /account/integrations/:provider/connect` (OAuth flow), `DELETE .../disconnect`. Integrations have real product implications: GitHub sync → projects, Twitter auto-share → blog publish webhook, LinkedIn cross-post → blog publish webhook, RSS feed → public endpoint `/u/{username}/feed.xml` (**new endpoint needed**).

#### 13.3.5 Tab: Billing

Two-column grid.

**"Your plan" card (left)**
- Plan banner: "PRO MEMBER" eyebrow (primary), "$12/month" big price, "Renews on 4 October 2026 · Unlimited AI drafts, advanced analytics, custom domain." description.
- Buttons: "Change plan" (outline → toast "Plan comparison is a demo"), "Cancel" (ghost → toast "Subscription kept").
- **Invoice history** — 3 rows: date, amount, status:
  - 4 Sep 2026 · $12.00 · Paid (emerald)
  - 4 Aug 2026 · $12.00 · Paid
  - 4 Jul 2026 · $12.00 · Paid

**Backend:** `GET /account/billing` → `{plan, price, renews_at, invoices[]}`; `POST /account/billing/change-plan`, `POST /account/billing/cancel`. Plan gates: AI drafts (ties to AI studio credits!), analytics depth, custom domain (ties to public profile URL).

**"Payment method" card (right)**
- Card row: CreditCard icon, "Visa ending 4242", "Expires 09/28".
- "Update card" button (outline, full width, UserRound icon) → toast "Card update is a demo here".

**Backend:** payment method via Stripe/payment provider — `GET /account/billing/payment-method` (last4, brand, exp), `POST /account/billing/setup-intent` for card update. Never store raw card data.

### 13.4 Feature Relationships

```
Settings (this feature)
├── Profile tab writes → profiles table → displayed on:
│   ├── Community Record (/u/$username) — name, headline, bio, location, website, avatar
│   ├── Account Overview (/account) — name, headline, bio
│   ├── Account shell sidebar — avatar, name, @username
│   └── Blog posts author byline — display_name
├── Visibility toggles gate →
│   ├── publicProfile → whether /u/$username serves content
│   └── showActivity → whether activity data is publicly visible
├── Preferences toggles gate →
│   ├── Email notifications (digest, comment replies, mentions, product)
│   └── In-app notification creation (partially — gap)
├── Security controls →
│   ├── Password → Supabase Auth credential
│   ├── 2FA → login flow challenge
│   └── Sessions → active login devices (sign-out revokes tokens)
├── Integrations connect →
│   ├── GitHub → project cards on Community Record
│   ├── X/Twitter → auto-share on blog publish
│   ├── LinkedIn → cross-post on blog publish
│   └── Personal site → RSS feed endpoint
└── Billing plan gates →
    ├── AI studio credits (unlimited AI drafts on Pro)
    ├── Advanced analytics (blog dashboard depth)
    └── Custom domain (public profile vanity URL)
```

**Cross-feature data consistency requirement:** the same `profiles` row is edited from THREE places — Settings Profile tab, Portfolio Studio (`savePublicProfile`), and implicitly the blog dashboard profile card. Backend must keep them consistent (single source of truth = `profiles` table).

### 13.5 Backend Endpoints Needed (prototype view — superseded by §8)

```
GET  /account/profile                  → profile fields + avatar + visibility flags
PUT  /account/profile                  → update fields (username change needs care)
POST /account/avatar                   → multipart upload (4MB, PNG/JPG)
GET  /account/notification-preferences → { digest, comments, mentions, product, ... }
PUT  /account/notification-preferences
POST /account/password                 → { current, new, confirm }
GET  /account/2fa                      → { enabled, enrolled_at }
POST /account/2fa/setup                → returns QR/secret for enrollment
DELETE /account/2fa                    → disable
GET  /account/sessions                 → [{ id, device, location, last_seen, current }]
DELETE /account/sessions/:id           → revoke one
POST /account/sessions/revoke-others   → revoke all except current
GET  /account/integrations             → [{ provider, connected, scopes, account }]
POST /account/integrations/:provider/connect    → OAuth init
DELETE /account/integrations/:provider           → disconnect
GET  /account/billing                  → { plan, price, renews_at, invoices[] }
POST /account/billing/change-plan      → { plan_id }
POST /account/billing/cancel           → cancel at period end
GET  /account/billing/payment-method   → { brand, last4, exp }
POST /account/billing/setup-intent     → Stripe setup for card update
GET  /u/:username/feed.xml             → RSS feed (Personal site integration)
```

### 13.6 Shared Account Shell (context)

`AccountShell` wraps `/account/*`:

- Sidebar: avatar + name + @username; nav = Overview, Notifications (unread badge), Activity, Settings; "Destinations" links out to Public profile, Blog dashboard, AI writing studio; "Profile 84% complete" widget → links here.
- `AccountCard`: titled card component used by all tabs.

Settings is one of 4 account destinations — the others are Overview (`/account`), Notifications (`/account/notifications`), Activity (`/account/activity`).

### 13.7 Gaps & Recommendations (prototype view)

| Gap | Recommendation |
|---|---|
| All saves are toast-only demos | Wire every tab to real endpoints; add loading/error states |
| Bio limit inconsistency | Settings shows /280 but profile allows 5000 — unify (recommend 280 for settings display, or raise counter) |
| Social handles not persisted | Add `socials` JSONB to profiles; render on Community Record Contact page |
| No in-app notification toggles | Add channel column (email vs in-app) to preferences |
| 2FA toggle without enrollment | Implement TOTP setup flow (QR code) before allowing enable |
| "Current session" has Sign out button | Should be disabled or relabeled "This device" — can't sign out of current session meaningfully |
| Username change has no strategy | Changing username breaks `/u/{old}` links — need redirect map or warning |
| Integrations are pure toggles | Each needs real OAuth + webhook wiring; RSS feed endpoint doesn't exist yet |
| Billing is fully mock | Needs Stripe (or provider) integration: plans, invoices, payment methods, webhooks for renewal/cancel |
| No danger zone | Missing: delete account, export data (GDPR), sign out everywhere — consider adding |
| Profile completeness widget | Sidebar shows "84% complete" — compute from filled fields server-side |
| Avatar upload not implemented | Wire to storage (Supabase Storage) with 4MB/PNG/JPG validation |
