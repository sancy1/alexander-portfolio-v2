# Feature: Career Matrix (Admin-Curated Professional Profile)

> **What it is:** An admin-owned "professional profile" sub-app showcasing the site owner's career data — skills/technology matrix, resume, work experience, and certifications. **Admin performs all CRUD; visitors read-only.** Some sidebar items link to standalone pages (`/resume`, `/experience`, `/certifications`); others are in-page anchors or dead ends.
>
> **Live URLs:**
> - Hub: https://craftfolio-storyforge.lovable.app/career-matrix
> - Resume: https://craftfolio-storyforge.lovable.app/resume
> - Experience: https://craftfolio-storyforge.lovable.app/experience
> - Certifications: https://craftfolio-storyforge.lovable.app/certifications
>
> **Source files:**
> - Routes: `src/routes/career-matrix.tsx`, `src/routes/resume.tsx`, `src/routes/experience.tsx`, `src/routes/certifications.tsx`
> - Shared chrome: `src/components/career-section-layout.tsx`
> - **No `src/lib/` data layer** — all data hardcoded in route files.

---

## 0. Ownership & Single-Source-of-Truth Rules (READ FIRST)

**Ownership:** Career Matrix is **admin-owned**. Admin has full CRUD (create, read, update, patch, delete) over all records. Visitors/regular users are **read-only** — no editing, no uploads.

**Single source of truth:** Several Career Matrix records duplicate data that already exists in other documented features. **The first system wins; Career Matrix only references it.**

| Career Matrix data | Already exists in | Single source of truth |
|---|---|---|
| Resume content (summary, jobs, education, skills, certifications) | Community Record `profiles.content.resume` + `content.experience` | **`profiles` table / Community Record API** — `/u/{username}/resume` already renders this |
| Experience entries (roles, companies, periods, tags) | Community Record `profiles.content.experience` | **Same `profiles.content` JSONB** |
| Certifications (title, issuer, date) | Community Record `profiles.content.certifications` | **Same `profiles.content` JSONB** |
| Awards | Community Record `profiles.content.awards` | **Same `profiles.content` JSONB** |
| Technology/skills groups | Community Record `profiles.content.technology` (different shape — see §3) | **Decide:** matrix groups are richer (mark + tone + grouping) — either extend `content.technology` schema or create `skills` table that BOTH features read |
| Contact info on resume (email, phone, LinkedIn, GitHub) | Settings profile fields + `profiles` columns | **`profiles` table** |

**Backend directive:** Do NOT create parallel tables for resume/experience/certifications/awards. Career Matrix pages should call the same endpoints that serve the Community Record (`GET /profiles/{username}` or a dedicated `GET /career-matrix` aggregate endpoint that JOINs `profiles.content`). When admin edits via Career Matrix CRUD, it writes to the same `profiles.content` JSONB — and the public profile `/u/{username}/resume` etc. automatically reflects it.

**Exception — Skills matrix:** the 4-group × 6-skill matrix with `mark`/`tone` badges has no equivalent in Community Record (which uses free-text tag chips). Recommend a dedicated `skills` table: `{ id, name, mark, tone, group, sort_order }` grouped by `skill_groups` — Career Matrix reads it; Community Record technology section could optionally consume it later.

---

## 1. Route Map & Navigation Structure

```
/career-matrix          → CareerMatrix (hub page, own inline sidebar)
├── sidebar "Resume"          → /resume          (CareerSectionLayout)
├── sidebar "Experience"      → /experience      (CareerSectionLayout)
├── sidebar "Technology"      → in-page #technology anchor (same page)
├── sidebar "Awards"          → ⚠️ DEAD — no `to`, no section, does nothing
├── sidebar "Certifications"  → /certifications  (CareerSectionLayout)
├── sidebar "Learning Journey"→ ⚠️ DEAD on hub page; CareerSectionLayout links to /learning-journey which DOESN'T EXIST
└── sidebar "CTA"             → ⚠️ DEAD on hub page; CareerSectionLayout links to /cta which DOESN'T EXIST
```

**Two different sidebars exist** (near-duplicates — consolidate backend-wise, they're the same nav):
- `career-matrix.tsx` inline `sideItems`: technology/awards/learning/cta have NO `to` (dead buttons, only highlight)
- `career-section-layout.tsx` `items`: technology→`/career-matrix`, learning→`/learning-journey` (404), cta→`/cta` (404), awards→no `to` (dead)

Both share: Medal icon header "Career Matrix / Professional profile", 7 nav items, collapse (68px), drag-resize 220–360px (double-click resets 252px), mobile drawer, floating menu button. State NOT persisted.

---

## 2. Page: Career Matrix Hub — `/career-matrix`

### 2.1 Sidebar (see §1 for structure)

### 2.2 Main content

| Element | Detail | Data source |
|---|---|---|
| Eyebrow | "MY EXPERTISE" uppercase primary | static |
| H1 | "Skills, Tools & Technologies" | static |
| Subtext | "Here are the technologies and tools I use to build robust, scalable and efficient solutions." | static |
| "Download Resume" button | Links to **`/contact`** — NOT a file download (mislabeled; see gaps) | route link |
| Stats card (3 rows) | 5+ Years Experience (Medal), 20+ Technologies (Sparkles), 100+ Projects Built (Trophy) | **hardcoded** — should aggregate: years from `profiles.created_at` or experience entries, tech count from skills table, projects count from projects table |
| Skill groups (4 articles) | Languages, Frontend, Backend, Tools & DevOps — each a card with 6 skill tiles | hardcoded `groups` array |

### 2.3 Skill tile anatomy (24 total)

Each tile = rounded icon box (`mark` text or symbol, `tone` = border/bg/text color classes) + name label below. Hover lifts + glows.

| Group | Skills (mark) |
|---|---|
| Languages | JavaScript(JS), TypeScript(TS), Python(Py), Java(Jv), C++(C+), SQL(DB) |
| Frontend | React(⚛), Next.js(N), Tailwind CSS(TW), HTML5(H5), CSS3(C3), Sass(S) |
| Backend | Node.js(N), Express.js(ex), Django(dj), REST API(API), GraphQL(GQ), Socket.io(S·) |
| Tools & DevOps | Git(Git), GitHub(GH), Docker(Dk), AWS(aws), Firebase(Fb), CI/CD(CI) |

**Backend model — `skills` table:**
```ts
{ id, name, mark (short label ≤4 chars), tone (preset enum: amber|sky|yellow|red|cyan|pink|lime|emerald|blue|violet|orange|zinc...), group ('Languages'|'Frontend'|'Backend'|'Tools & DevOps'|custom), sort_order, is_active }
```
`mark` and `tone` should be preset enums/keys, not raw Tailwind classes — frontend maps tone key → classes. Admin CRUD manages skills + groups.

---

## 3. Page: Resume — `/resume`

Wrapped in `CareerSectionLayout activeId="resume"`. Renders a **print-styled 2-page resume document** (white paper look on dark UI).

### 3.1 Page chrome

| Element | Detail |
|---|---|
| Header row | "Professional profile" eyebrow + "Resume" H1 + **"Download Resume" button → `window.print()`** (browser print, not file download) |

### 3.2 Resume Page 1 (`article`, 250px sidebar + content grid)

**Left sidebar (dark navy `#101c42`):**
- Portrait photo (80×80 rounded, `hero-portrait.jpg` — hardcoded asset)
- Name "Alex Johnson" + title "Software Engineer"
- Contact rows: location, email, phone, LinkedIn, GitHub (all hardcoded strings)
- "Download Resume" button → `window.print()`
- "Core strengths" list: Technical Leadership, System Architecture, Product Strategy, Team Mentorship

**Right content (2-col grid):**
- **Summary** — paragraph (hardcoded)
- **Experience** — 3 jobs: `{role, period, company, points[]}` — Senior SWE @ AceTech (Jan 2023–Present, 3 bullets), SWE @ InnovaSoft (Jun 2021–Dec 2022, 3 bullets), Frontend Dev @ Creative Dash (Jan 2019–May 2021, 2 bullets)
- **Education** — B.Sc. Computer Science, Stanford University, 2016–2020
- **Skills** — 3 comma-separated lines + two progress bars (86%, 78% — decorative, no labels)
- **Certifications** — 3 entries: AWS Certified Developer 2023, Meta Front-End Developer 2022, JavaScript Algorithms 2021 (name + issuer + year)

### 3.3 Resume Page 2

- Header: name + title + "Resume · Page 2"
- **Selected Projects** — 3 projects: name + description + tech line (hardcoded)
- **Leadership & Impact** — 4 bullet points (mentored 8 engineers, reduced defects 32%, stakeholder roadmaps, 99.95% reliability)
- **Community** — 3 entries: Open Source Contributor, Technical Speaker, Volunteer Mentor
- Footer: email + "Page 2 of 2"

### 3.4 Data mapping

All resume content should come from **`profiles` table** (single source of truth per §0):
- Contact rows → `profiles.contact_email`, `profiles.location`, `profiles.website` + social handles (gap: phone not in MemberProfile — add `phone` field or drop)
- Summary → `profiles.bio` or `content.resume[0]`
- Experience → `profiles.content.experience` (same entries as `/u/{username}/experience` — note format differs: resume wants `points[]` bullets, profile wants `description` paragraph — **schema must support both or map**) 
- Education → `content.resume` entries or new `education` field
- Skills → skills table (§2.3) or `content.technology`
- Certifications → `content.certifications`
- Projects/Leadership/Community → `content.projects`, new fields needed

**File upload/download:** "Download Resume" is `window.print()` only — **no PDF generation, no file upload anywhere on this page**. If backend wants real PDF: add `GET /career-matrix/resume.pdf` render endpoint or client-side print CSS (already print-friendly).

---

## 4. Page: Experience — `/experience`

`CareerSectionLayout activeId="experience"`.

### 4.1 Left intro column

| Element | Detail |
|---|---|
| Eyebrow | "MY JOURNEY" |
| H1 | "Work Experience" |
| Subtext | "My professional journey and the places where I've learned, grown and contributed." |
| Stats card (4 rows) | 5+ Years of Experience, 3 Companies Worked, 8+ Projects Delivered, 100% Commitment — **hardcoded; should derive from experience records** |

### 4.2 Timeline (right)

Vertical gradient line + dot markers; each job = card in 2-col grid (period right-aligned | card).

Job card anatomy: `{mark}` initials tile (tone colors), role (H2), company, body paragraph, `tags[]` chips.

| # | role | company | period | tags |
|---|---|---|---|---|
| 1 | Senior Software Engineer | AceTech Solutions | Jan 2023 — Present | React, Node.js, TypeScript, AWS |
| 2 | Software Engineer | InnovaSoft | Jun 2021 — Dec 2022 | React, Node.js, MongoDB, Docker |
| 3 | Frontend Developer | Creative Dash | Jan 2020 — May 2021 | HTML, CSS, JavaScript, jQuery |
| 4 | Software Developer Intern | TechStart Inc. | Jun 2019 — Dec 2019 | JavaScript, PHP, MySQL |

Footer: "Building the next chapter" + Code2 icon.

**Data model — `experience` records** (same as `profiles.content.experience` entries but richer):
```ts
{ id, role/title, company, period_start, period_end ('Present' allowed),
  location?, body/description, achievements[] (optional), tags[]/tech[],
  mark (auto-derived initials or explicit), tone, sort_order }
```
Note discrepancy: profile `content.experience` has 2 entries; this page has 4 — **reconcile: single `experience` table feeds both** (profile section shows subset or all).

---

## 5. Page: Certifications — `/certifications`

`CareerSectionLayout activeId="certifications"`.

### 5.1 Left column

| Element | Detail |
|---|---|
| Eyebrow | "MY LEARNING" |
| H1 | "Certifications & Achievements" |
| Subtext | "A collection of my certifications, courses and achievements..." |
| Stats grid (2×2 → 1col) | 8+ Courses Completed, 5+ Certifications, 300+ Hours Learned, 12+ Skills Acquired — **hardcoded aggregates** |

### 5.2 Tabs (4) — ⚠️ ALL SHOW SAME CONTENT

`["Certifications", "Online Courses", "Workshops", "Achievements"]` — clicking switches `activeTab` state but **the grid below always renders the same `certifications` array regardless of tab**. Tabs are decorative. Backend must either implement per-tab filtering (`type` field on records) or remove tabs.

### 5.3 Certification cards (6)

Grid 3→2 cols; each card: icon/mark tile (tone), title, issuer, "Issued: {date}", **"Verify ↗" link button — NO href, dead**.

| title | issuer | date |
|---|---|---|
| AWS Certified Cloud Practitioner | Amazon Web Services | Feb 2024 |
| Meta Front-End Developer | Meta | Dec 2023 |
| Responsive Web Design | freeCodeCamp | Oct 2023 |
| JavaScript Algorithms and Data Structures | freeCodeCamp | Sep 2023 |
| Docker & Kubernetes | Udemy | Aug 2023 |
| AI For Everyone | Coursera | Jul 2023 |

**Data model:** `{ id, title, issuer, issued_date, credential_url (for Verify), type: 'certification'|'course'|'workshop'|'achievement', icon/mark, tone, credential_id? }` — same source as `profiles.content.certifications` but needs `credential_url` + `type` fields added.

### 5.4 "Currently Learning" section

4 items: `{title, body, icon, tone}` — System Design, LangChain, Advanced Node.js, DevOps with Docker.

→ `learning_goals[]`: `{ title, description, icon, status }` — admin-managed.

---

## 6. Admin CRUD Requirements (Career Matrix)

All records admin-owned. Recommended endpoints:

```
// Aggregate read (public)
GET /career-matrix                    → { stats, skills_groups[], } 
GET /career-matrix/resume             → full resume document JSON
GET /career-matrix/experience         → { stats, jobs[] }
GET /career-matrix/certifications     → { stats, certifications[], learning[], tabs }

// Admin CRUD (auth + admin role)
GET/POST/PUT/DELETE /admin/skills
GET/POST/PUT/DELETE /admin/skill-groups
GET/POST/PUT/DELETE /admin/experience
GET/POST/PUT/DELETE /admin/certifications
GET/POST/PUT/DELETE /admin/learning-goals
GET/POST/PUT/DELETE /admin/resume-sections   (or write via profiles.content)
```

Resume/experience/certifications writes should target the **same `profiles.content` JSONB** per §0 — admin edits reflect on `/u/{username}/*` automatically.

---

## 7. File Uploads & Downloads

| Feature | Current | Backend need |
|---|---|---|
| Resume download | `window.print()` only | Optional: `GET /career-matrix/resume.pdf` (server-rendered PDF) or keep print |
| Portrait photo | hardcoded asset | Reuse `profiles.avatar_url` — single source |
| Credential verification | dead "Verify" button | Store `credential_url` per certification; link out |
| No file uploads exist on any Career Matrix page | — | If admin uploads resume PDF/certificates: `POST /admin/uploads` → storage |

---

## 8. Gaps & Recommendations

| Gap | Severity | Recommendation |
|---|---|---|
| Awards / Learning Journey / CTA sidebar items are dead (no content, some link to 404 routes `/learning-journey`, `/cta`) | 🔴 High | Build the pages or remove nav items; backend needs `awards` (exists in profile content!), `learning_journey`, `cta` endpoints |
| Two near-duplicate sidebars with inconsistent links | 🟠 High | Consolidate to one nav config driven by backend route registry |
| "Download Resume" goes to `/contact`, not a download | 🟠 High | Fix link or implement real PDF endpoint |
| Certifications tabs don't filter | 🟠 High | Add `type` field; filter per tab |
| "Verify" buttons have no links | 🟠 High | Add `credential_url` field |
| Stats are hardcoded everywhere | 🟠 High | Compute server-side from actual records |
| Resume duplicates profile content in different shape | 🟠 High | Single `profiles.content` source; resume page = alternate renderer of same data |
| Experience counts differ (2 in profile vs 4 here) | 🟠 High | One `experience` table; both UIs read it |
| No phone field for resume contact | 🟡 Medium | Add `phone` to profiles or drop from resume |
| Sidebar state not persisted | 🟡 Low | localStorage like other sidebars |
| Skills `tone`/`mark` are Tailwind classes | 🟡 Medium | Store preset keys; frontend maps to styles |
| Print styles unverified for 2-page layout | 🟡 Low | Test `window.print()` output; add print CSS |
