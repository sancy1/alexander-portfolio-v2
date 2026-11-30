# Feature: Community Record (Public Portfolio Profile)

> **What it is:** The public-facing "community record" of a member — a full developer portfolio living at `/u/{username}`. Any visitor (logged in or not) can browse a member's profile, about page, projects, blog posts, interests, resume, experience, technology stack, awards, certifications, and contact info. The owner can edit it manually or generate the entire content with an AI writer ("Portfolio Studio").
>
> **Live example:** https://craftfolio-storyforge.lovable.app/u/alexbuilds
>
> **Source files:**
> - Routes: `src/routes/u.$username*.tsx` (13 files)
> - Components: `src/components/public-profile/profile-shell.tsx`, `profile-top-nav.tsx`, `profile-pages.tsx`, `profile-studio.tsx`
> - Data/logic: `src/lib/public-profile-data.ts`, `src/lib/public-profile.functions.ts`, `src/lib/public-profile-ai.functions.ts`, `src/lib/public-profile-ai.server.ts`

---

## 1. Route Map

| URL | Route file | Component | Purpose |
|---|---|---|---|
| `/u/$username` | `u.$username.index.tsx` | `PublicProfileHome` | Profile home / landing |
| `/u/$username/about` | `u.$username.about.tsx` | `PublicProfileSection section="about"` | About page |
| `/u/$username/projects` | `u.$username.projects.tsx` | `PublicProfileSection section="projects"` | Projects grid |
| `/u/$username/blog` | `u.$username.blog.tsx` | `PublicProfileBlog` | Member's blog posts |
| `/u/$username/interest` | `u.$username.interest.tsx` | `PublicProfileSection section="interest"` | Interests |
| `/u/$username/resume` | `u.$username.resume.tsx` | `PublicProfileSection section="resume"` | Resume snapshot |
| `/u/$username/experience` | `u.$username.experience.tsx` | `PublicProfileSection section="experience"` | Experience timeline |
| `/u/$username/technology` | `u.$username.technology.tsx` | `PublicProfileSection section="technology"` | Tech stack |
| `/u/$username/awards` | `u.$username.awards.tsx` | `PublicProfileSection section="awards"` | Awards |
| `/u/$username/certifications` | `u.$username.certifications.tsx` | `PublicProfileSection section="certifications"` | Certifications |
| `/u/$username/contact` | `u.$username.contact.tsx` | `PublicProfileSection section="contact"` | Contact page |
| `/u/$username/edit` | `u.$username.edit.tsx` | `ProfileStudio` | AI Portfolio Studio (owner only) |

All section routes are thin wrappers — one shared component `PublicProfileSection` renders every section differently based on the `section` prop. The layout route `u.$username.tsx` loads the profile via `getPublicProfile({ username })` and throws `notFound()` ("Portfolio not found") when the profile doesn't exist.

---

## 2. Shared Chrome (appears on every profile page)

### 2.1 Profile Top Nav — `profile-top-nav.tsx`

Fixed header (5.5rem tall) shown **only inside profile pages** — replaces global nav.

| Element | Behavior | Data/Backend |
|---|---|---|
| Logo + "DevPortfolio" | Links to `/` (site home) | static |
| Hamburger menu button | Toggles dropdown | client state |
| Dropdown menu | "Home" → `/u/$username`, "Blog" → `/u/$username/blog`; closes on route change, Escape, or outside click | static links |
| Theme toggle | Sun/Moon switch via `useTheme()` | client-side theme |
| `UserMenu` (appearance="profile") | Account menu (avatar dropdown) | auth session |

### 2.2 Profile Sidebar — `profile-shell.tsx`

Left sidebar, sticky, desktop only (mobile gets a hamburger drawer instead).

| Element | Behavior | Data/Backend |
|---|---|---|
| Member avatar + name + @username | Header block; avatar falls back to initials | `profile.avatar_url`, `display_name`, `username` |
| 11 nav items | Profile, About, Project, Blog, Interest, Resume, Experience, Technology, Awards, Certifications, Contact — each links to its route; active item highlighted | static route map |
| "Share portfolio" button | Copies `${origin}/u/{username}` to clipboard, toast "Public portfolio link copied" | `navigator.clipboard` — no backend |
| "Collapse sidebar" | Toggles collapsed (68px icon-only) state | persisted in `localStorage` key `public-profile-sidebar-collapsed` |
| Drag-to-resize handle | Pointer-drag resizes 220–360px, double-click resets to 244px, keyboard arrows work too | width persisted in `localStorage` key `public-profile-sidebar-width` |
| Mobile drawer | Below `lg`, hamburger opens full nav drawer; closes on route change/Escape | client state |

**Backend note:** sidebar width/collapse are pure UX preferences — could be persisted server-side per user later, but localStorage is acceptable.

### 2.3 Data loading

`u.$username.tsx` loader calls `getPublicProfile({ username })`:
- If `username === 'alexbuilds'` → returns hardcoded `demoProfile` (no DB hit).
- Otherwise queries **Supabase `profiles` table**: `id, username, display_name, headline, bio, location, avatar_url, contact_email, website, available, content, created_at` filtered by `username`.
- Returns `null` → 404 page.

**Backend requirement:** `GET /profiles/:username` (public, no auth) returning the full `MemberProfile` object. The `content` field is a JSONB column keyed by section name.

---

## 3. Data Model

### 3.1 `MemberProfile` (`src/lib/public-profile-data.ts`)

```ts
type MemberProfile = {
  id: string;               // 'demo' for the sample, else Supabase user id
  username: string;         // URL slug, e.g. 'alexbuilds'
  display_name: string;     // 'Alex Johnson'
  headline: string;         // 'Software Engineer · Technical Writer'
  bio: string;              // long bio (up to 5000 chars)
  location: string;         // 'Lagos, Nigeria'
  avatar_url: string;       // image URL (falls back to initials)
  contact_email: string;    // shown on Contact page (mailto link)
  website: string;          // external HTTPS link
  available: boolean;       // shows "● Open to opportunities"
  content: PortfolioContent;// per-section entry arrays (see below)
  created_at: string;       // ISO date → "Member since {year}"
};
```

### 3.2 `PortfolioEntry` — the universal content unit

Every section's items share ONE shape:

```ts
type PortfolioEntry = {
  title: string;        // max 160 chars — entry heading
  subtitle: string;     // max 180 chars — label/period/category/credential body
  description: string;  // max 3000 chars (AI gen caps at 1200) — body text
  tags: string;         // max 500 chars — comma-separated tags rendered as chips
  url: string;          // max 1000 chars — HTTPS-only external link (validated)
};
```

`PortfolioContent = Record<string, PortfolioEntry[]>` — keys are section names: `about`, `projects`, `interest`, `resume`, `experience`, `technology`, `awards`, `certifications`, `contact`, plus a special non-section key `now` ("Currently" card on home).

**Backend implication:** one `portfolio_entries`-style JSONB structure (or normalized table with `section` column) serves ALL sections. Validation rules from `savePublicProfile`: title ≤160, subtitle ≤180, description ≤3000, tags ≤500, url must be empty or `https://`, max 30 entries per section.

### 3.3 SEO meta

`profileMeta(username, section)` generates per-page `<title>` ("{Section} · @{username} | DevPortfolio"), description, `og:type=profile`, twitter card. Backend just needs the username + section name.

---

## 4. Page-by-Page Feature Breakdown

### 4.1 Profile Home — `/u/$username` (`PublicProfileHome`)

| # | Feature | Details | Data source |
|---|---|---|---|
| 1 | Breadcrumb label | "Developer community / Public portfolio" | static |
| 2 | "Share profile" button | Copies profile URL to clipboard | client |
| 3 | Avatar | 36→48 size responsive, rounded, primary glow ring; initials fallback | `avatar_url` |
| 4 | "Example portfolio" badge | Shown only when `profile.id === 'demo'` | `id` |
| 5 | Username | `@{username}` in primary color | `username` |
| 6 | Display name | H1, 3xl–4xl bold | `display_name` |
| 7 | Headline | Primary-colored line under name | `headline` |
| 8 | Bio | Max-width paragraph, fallback "A developer portfolio, ready for a new story." | `bio` |
| 9 | Meta row | Location (MapPin icon), "Community member" (Code2 icon), "● Open to opportunities" (only if `available`) | `location`, `available` |
| 10 | "Get in touch" CTA | → `/u/$username/contact` | route |
| 11 | "View resume" CTA | → `/u/$username/resume`, ArrowUpRight icon | route |
| 12 | "Edit portfolio" CTA | → `/u/$username/edit`, **only when logged-in user's id === profile.id** | `useMemberSession()` |
| 13 | Stats strip (4 counters) | Projects count, Technologies count (sum of all tag chips across technology entries), Certifications count, Member since (year from `created_at`) | `content.*` lengths |
| 14 | "Selected work" section | Up to 3 `ProjectCard`s + "All projects →" link | `content.projects` |
| 15 | ProjectCard | 16:9 gradient header with "PROJECT / 0N" label, subtitle, title, description, tag chips, "View project" external link (HTTPS only) | `PortfolioEntry` |
| 16 | "Latest posts" section | Only rendered if member has posts; up to 3 `PostCard`s + "All posts →" | **blog `posts` filtered by `post.author.name === profile.display_name`** |
| 17 | PostCard (profile variant) | Category badge header, date · read time, title, excerpt, likes/comments counts, "Read post" → `/blog/$postId` | blog `Post` type |
| 18 | "Engineering focus" section | All `content.technology` entries: Code2 icon, title, description, tags | `content.technology` |
| 19 | "A little about me" section | First `content.about[0].description` (fallback bio), "More about {firstName} →" link | `content.about` |
| 20 | "Now" card | First `content.now[0]` entry: pulsing dot, subtitle ("Currently"), title, description, tags, "Follow along" external link (HTTPS only) | `content.now` |

**Backend notes:**
- Stats counters are computed client-side from content lengths — backend can precompute or let client derive.
- "Latest posts" currently filters the **global mock blog posts array by author display name** — real implementation needs `GET /profiles/:username/posts` or posts filtered by `author_id`.

### 4.2 Section Pages — `PublicProfileSection` (shared by 9 routes)

Common header on every section page:
- `@{username} / {Section title}` eyebrow
- H1 title + subtitle (per-section copy from `titles` map)
- Right side: **"Print resume"** button (resume only, calls `window.print()`) OR **share icon** (all other sections, copies portfolio URL)

Per-section layouts:

#### About (`section="about"`)
- Two-column grid (700px+): left = bio paragraph + numbered entries (`01 / {subtitle}`, title, description); right = sticky avatar card (square, name, headline, location).
- Empty state if no entries: "{Section} are on the way — {name} hasn't added anything here yet."

#### Projects (`section="projects"`)
- Search input: filters entries by title+tags+description (client-side `includes`).
- Grid of `ProjectCard`s (same component as home).
- Empty states differ for no-data vs no-search-match.

#### Interest (`section="interest"`)
- 2-col grid of cards: Heart icon, subtitle, title, description, tags.

#### Resume (`section="resume"`)
- Single-column "profile-resume" document style with primary left border.
- Header: display_name, headline, location.
- Lists `content.resume` entries (title, subtitle, description with top border separators) **then appends `content.experience` entries** with BriefcaseBusiness icon — resume merges two content sections.
- Print button triggers browser print (resume is meant to be printed/PDF'd).

#### Experience (`section="experience"`)
- Vertical timeline: left border with dot markers, entries show subtitle (period), title (role), description, tags.

#### Technology (`section="technology"`)
- Two-column rows per entry: left = Code2 icon + title + subtitle; right = description + tags. Border-separated list.

#### Awards (`section="awards"`)
- Cards with Trophy icon in bordered square, subtitle, title, description.

#### Certifications (`section="certifications"`)
- 2-col grid cards: BadgeCheck icon + "CREDENTIAL / 0N" label, title, subtitle (issuing body), description, tags, "View credential" external link (HTTPS only).

#### Contact (`section="contact"`)
- Two columns:
  - Left: "Let's make something meaningful." heading + intro + `content.contact` entries (title + description blocks with primary left border).
  - Right: contact cards — `mailto:` email card (Mail icon), website card (Globe icon, HTTPS only), location card (MapPin). Empty state if none provided.

#### Blog (`PublicProfileBlog` — separate component)
- Header: `@{username} / Blog` eyebrow, "Blog" H1, share button, subtitle "Notes, deep dives and lessons from building in public."
- Post count line: "{n} posts · newest first" (sorted by date desc).
- Grid (1→2→3 cols) of profile `PostCard`s.
- "Show older posts" button reveals +3 at a time with "Showing X of N posts" counter.
- Posts come from the same global blog `posts` array filtered by author name — **backend needs per-author post listing**.

---

## 5. Portfolio Studio — `/u/$username/edit` (`ProfileStudio`)

Owner-only AI content generator. Non-owners see a lock screen ("The Portfolio Studio is for the owner") with sign-in link.

### 5.1 Access control
- `isOwner = identity.user.id === profile.id` via `useMemberSession()`.
- Non-owner → lock card, no form.

### 5.2 Input form (left column, 3 sections)

**"Who you are"** — Full name (required), Current role (required), Years of experience, Company or school, Location.

**"Your craft"** — Key skills (required, comma-separated), Projects you have built (textarea, one per line), Achievements and awards, Education, Interests.

**"How it should read"** — Tone select (Professional/Warm/Bold/Visionary), Audience select (Recruiters/Clients/Community/Mixed), "Anything else" notes textarea.

Validation: requires `currentRole` + `keySkills` before generating.

### 5.3 Generation flow
1. Submit → `generatePortfolioContent` server function (auth-required).
2. Server calls **Lovable AI Gateway** (`https://ai.gateway.lovable.dev/v1`) with model `openai/gpt-6-astra`, structured output schema.
3. System prompt enforces: employer-ready tone, **never invent** employers/dates/degrees/awards/metrics/links, fill only sections with source material, HTTPS-only URLs.
4. Output schema: `headline`, `bio`, + arrays for all 9 content sections (max counts per section: about 6, projects 6, interest 5, resume 6, experience 6, technology 6, awards 5, certifications 5, contact 5).
5. Error mapping: 402 → out of AI credits; 401/403 → unavailable; 429/5xx → busy; else generic failure.

### 5.4 Draft preview (right column, sticky)
- Shows generated headline, bio, and per-section entry counts with first 3 entries each.
- "Publish to my portfolio" button → `savePublicProfile` server function.

### 5.5 Publish (`savePublicProfile`)
- Auth-required server function, zod-validated.
- Updates Supabase `profiles` row: `display_name, headline, bio, location, contact_email, website, available, content` (all 9 sections).
- **Replaces all content sections** of the public profile — warning text says so explicitly.
- On success: toast + `router.invalidate()` refreshes profile data.

**Backend requirements:**
- `POST /profiles/ai-generate` — accepts career details schema, returns structured `GeneratedProfileContent`.
- `PUT /profiles/me` (or PATCH) — saves profile fields + content JSONB.
- AI gateway integration with credit metering (402 handling implies a credits system exists platform-side).

---

## 6. Feature Relationships

```
Community Record (this feature)
├── feeds FROM: profiles table (Supabase), blog posts (author match), member session (owner check)
├── feeds TO:
│   ├── Account Settings "View public profile" button → /u/$username
│   ├── Account shell "Public profile" destination link
│   ├── Blog dashboard profile card (same person, different view)
│   └── Blog posts' author names link conceptually back here
├── shares data with:
│   ├── Account Settings Profile tab (same fields: name, username, email, headline, location, website, bio, socials)
│   └── AI Portfolio Studio (writes the same profiles.content JSONB)
└── depends on:
    ├── Auth (Supabase) for owner-only edit + save
    ├── AI Gateway for content generation
    └── Blog system for the Blog tab + Latest posts section
```

**Key insight for backend:** the profile `content` JSONB and the settings profile fields overlap heavily — decide whether settings edits write to the same `profiles` columns (they should: `display_name`, `headline`→role, `bio`, `location`, `website`, `contact_email`). Social handles (github/twitter/linkedin) currently exist ONLY in settings form state — they're not in `MemberProfile` yet (**gap**: add `socials` JSONB or columns if they should appear publicly).

---

## 7. Gaps & Recommendations

| Gap | Recommendation |
|---|---|
| Profile blog posts filtered by display name string | Use `author_id`/`username` FK on posts; add `GET /profiles/:username/posts` |
| Social links (GitHub/X/LinkedIn) collected in Settings but not stored/shown on profile | Add `socials` field to MemberProfile + render on Contact/home |
| `contact_email`/`website` empty in demo | Contact page shows fallback empty state — fine, but ensure settings save writes these |
| No follower/following counts on profile | Blog dashboard has them; consider adding to profile header for social proof |
| Resume "Print" uses `window.print()` | Works, but consider a dedicated print stylesheet or PDF endpoint |
| Projects have no detail page | `ProjectCard` "View project" only shows if entry has HTTPS url — no internal project detail route exists (unlike main site's `/projects/$projectId`) |
| `now` section not editable via Studio UI section list | Studio generates it? Actually `now` isn't in `sectionNames` — it's a separate content key only in demo data. AI schema doesn't generate `now` entries (**gap**: either add to schema or drop the feature) |
| Certifications/awards have no verification | "View credential" is just an external link — no credential verification system |
