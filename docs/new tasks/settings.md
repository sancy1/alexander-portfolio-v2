# Feature: Account Settings

> **⚠️ Superseded by `settings-center-design.md`** — this file is the original Lovable prototype spec (UI/UX reference). The architecture design, per-service inventory, implementation plan, and success metrics live in `settings-center-design.md`.
>
> **What it is:** The member's account configuration center — profile details, email/notification preferences, security (password, 2FA, sessions), connected app integrations, and billing plan. Lives at `/account/settings` inside the Account area, organized as 5 tabs.
>
> **Live URL:** https://craftfolio-storyforge.lovable.app/account/settings
>
> **Source files:**
> - Route: `src/routes/account.settings.tsx`
> - Shared chrome: `src/components/account/account-shell.tsx` (sidebar + `AccountCard`)
> - Related: `src/routes/account.index.tsx` ("Edit profile" → here), `src/routes/account.notifications.tsx` ("Notification preferences" quick link → here), `src/lib/public-profile.functions.ts` (`savePublicProfile` — overlapping data)

---

## 1. What This Feature Is For

Settings is where the member controls **who they are** (profile), **what reaches them** (notification preferences), **how they sign in** (security), **what connects to their account** (integrations), and **what they pay for** (billing). It is the control panel that feeds every other feature — the profile fields here are the same identity shown on the public Community Record, the notification toggles gate the Activity/Notifications feeds, and the billing plan gates AI studio credits.

---

## 2. Page Layout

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

---

## 3. Tab-by-Tab Feature Breakdown

### 3.1 Tab: Profile

Two-column layout (1.5fr form + 0.5fr side cards on xl).

#### 3.1.1 "Profile details" card (left)

Form fields in a 2-col grid (stack on mobile):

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

#### 3.1.2 "Profile photo" card (right)

- Current photo: `hero-portrait.jpg` asset, 80×80 rounded, primary ring.
- "Upload new" button → toast "Photo picker is a demo in this preview" (**not implemented**).
- Hint: "PNG or JPG, up to 4 MB."

**Backend:** `POST /account/avatar` — multipart upload, 4MB limit, PNG/JPG, store to `profiles.avatar_url`. Currently hardcoded image.

#### 3.1.3 "Visibility" card (right)

Two toggle switches:

| Toggle | Key | Label | Hint | Effect |
|---|---|---|---|---|
| `publicProfile` | Public profile | "Anyone can view your profile page" | ON | Controls whether `/u/{username}` is publicly accessible — needs backend enforcement (private profiles → 404 or login wall) |
| `showActivity` | Show activity | "Display recent reads and posts publicly" | ON | Controls whether activity/reading history is visible to others — ties to Activity Center privacy |

**Backend:** `profiles.public_profile` bool, `profiles.show_activity` bool. Public profile loader must check `publicProfile` before serving.

### 3.2 Tab: Preferences

Single "Email & notifications" card — 4 toggle rows, each in a bordered sub-card:

| Toggle | Key | Label | Hint (what triggers the email) |
|---|---|---|---|
| `digest` | Weekly digest | "A Monday summary of top articles in your topics" | weekly email |
| `comments` | Comment replies | "When someone replies to your comment" | comment notifications |
| `mentions` | Mentions | "When someone mentions @{username}" | @-mention notifications (dynamic username interpolation) |
| `product` | Product updates | "Occasional news about new features" | marketing/product email |

- "Save preferences" button → toast.

**Backend:** `GET/PUT /account/notification-preferences` — JSONB prefs object. These gate email sending AND possibly in-app notification creation. Note overlap: in-app notification toggles may also belong here (currently only email prefs shown — **gap**: no in-app notification channel toggles).

### 3.3 Tab: Security

Two-column grid.

#### 3.3.1 "Password" card (left)

| Field | ID | Type | Notes |
|---|---|---|---|
| Current password | `cur` | password | placeholder "••••••••" |
| New password | `new` | password | |
| Confirm new password | `conf` | password | must match `new` |

- "Update password" button (Shield icon) → toast "Password updated" (**demo — no real change**).

**Backend:** `POST /account/password` — verify current, validate strength, update hash. Needs Supabase Auth `updateUser`.

#### 3.3.2 "Two-factor authentication" card (right, top)

- "Authenticator app" label + hint "Adds a one-time code at sign-in."
- Switch, `defaultChecked` (ON) → toast on toggle "Two-factor enabled/disabled" (**demo**).

**Backend:** TOTP 2FA setup — requires QR provisioning flow (Supabase Auth MFA supports this). Currently just a toggle with no enrollment.

#### 3.3.3 "Active sessions" card (right, bottom)

List of 3 session rows: device label + recency + "Sign out" button:

| Device | When | Action |
|---|---|---|
| MacBook Pro · Lagos | "Current session" | Sign out (should probably be disabled or "this device") |
| iPhone 15 · Lagos | "2 hours ago" | Sign out |
| Chrome · Abuja | "3 days ago" | Sign out |

- Each row: bordered card, device name (medium), timestamp (muted), ghost "Sign out" button → toast "Session signed out" (**demo**).

**Backend:** `GET /account/sessions` → `[{id, device, location, last_seen, current}]`; `DELETE /account/sessions/:id` or `POST /account/sessions/revoke`. Supabase Auth has session management APIs.

### 3.4 Tab: Integrations

"Connected apps" card — 2×2 grid of integration cards:

| App | Icon | Description | Default state | Button behavior |
|---|---|---|---|---|
| GitHub | Github | "Sync repositories into project cards" | Connected (true) | "✓ Connected" outline → click toasts "Disconnected" |
| X / Twitter | Twitter | "Auto-share new published articles" | Connected (true) | same toggle |
| LinkedIn | Linkedin | "Cross-post long-form pieces" | Not connected (false) | "🔌 Connect" → toast "Connected" |
| Personal site | Globe | "Publish an RSS feed to your domain" | Not connected (false) | same |

Each card: icon chip, name, description, Connect/Connected button.

**Backend:** `GET /account/integrations` → `[{provider, connected, scopes}]`; `POST /account/integrations/:provider/connect` (OAuth flow), `DELETE .../disconnect`. Integrations have real product implications: GitHub sync → projects, Twitter auto-share → blog publish webhook, LinkedIn cross-post → blog publish webhook, RSS feed → public endpoint `/u/{username}/feed.xml` (**new endpoint needed**).

### 3.5 Tab: Billing

Two-column grid.

#### 3.5.1 "Your plan" card (left)

- Plan banner: "PRO MEMBER" eyebrow (primary), "$12/month" big price, "Renews on 4 October 2026 · Unlimited AI drafts, advanced analytics, custom domain." description.
- Buttons: "Change plan" (outline → toast "Plan comparison is a demo"), "Cancel" (ghost → toast "Subscription kept").
- **Invoice history** — 3 rows: date, amount, status:
  - 4 Sep 2026 · $12.00 · Paid (emerald)
  - 4 Aug 2026 · $12.00 · Paid
  - 4 Jul 2026 · $12.00 · Paid

**Backend:** `GET /account/billing` → `{plan, price, renews_at, invoices[]}`; `POST /account/billing/change-plan`, `POST /account/billing/cancel`. Plan gates: AI drafts (ties to AI studio credits!), analytics depth, custom domain (ties to public profile URL).

#### 3.5.2 "Payment method" card (right)

- Card row: CreditCard icon, "Visa ending 4242", "Expires 09/28".
- "Update card" button (outline, full width, UserRound icon) → toast "Card update is a demo here".

**Backend:** payment method via Stripe/payment provider — `GET /account/billing/payment-method` (last4, brand, exp), `POST /account/billing/setup-intent` for card update. Never store raw card data.

---

## 4. Feature Relationships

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

---

## 5. Backend Endpoints Needed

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

---

## 6. Shared Account Shell (context)

`AccountShell` wraps `/account/*`:

- Sidebar: avatar + name + @username; nav = Overview, Notifications (unread badge), Activity, Settings; "Destinations" links out to Public profile, Blog dashboard, AI writing studio; "Profile 84% complete" widget → links here.
- `AccountCard`: titled card component used by all tabs.

Settings is one of 4 account destinations — the others are Overview (`/account`), Notifications (`/account/notifications`), Activity (`/account/activity`).

---

## 7. Gaps & Recommendations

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
