# Feature: Recommendations & Professional Network

> **What it is:** A social-proof sub-app with 5 pages — Recommendations, Testimonials, Endorsements, Mentors, Peers — all sharing one sidebar. Visitors read community praise; **signed-in users can write recommendations** (currently a mailto link — must become a real auth-gated submission flow). Admin owns/moderates all content.
>
> **Live URLs:**
> - Hub: https://craftfolio-storyforge.lovable.app/recommendations
> - Testimonials: https://craftfolio-storyforge.lovable.app/testimonials
> - Endorsements: https://craftfolio-storyforge.lovable.app/endorsements
> - Mentors: https://craftfolio-storyforge.lovable.app/mentors
> - Peers: https://craftfolio-storyforge.lovable.app/peers
>
> **Source files:**
> - Routes: `src/routes/recommendations.tsx`, `testimonials.tsx`, `endorsements.tsx`, `mentors.tsx`, `peers.tsx`
> - Shared chrome: `src/components/recommendation-nav.tsx`
> - Assets: `src/assets/recommendation-{arjun,david,maria,sarah}.jpg`
> - **No `src/lib/` data layer** — all data hardcoded per route file.

---

## 0. Ownership & Write Rules

- **Admin** owns all recommendation content (CRUD + moderation).
- **Visitors** read everything.
- **Signed-in users** can submit recommendations — the "Want to recommend?" card currently links to `mailto:alex@example.com` — **must be replaced by an auth-gated submission flow**: unauthenticated click → redirect to `/signup` or `/login`; authenticated → recommendation form.
- Submitted recommendations likely need **admin approval** before appearing publicly (moderation queue) — recommend `status: pending|approved|rejected`.

---

## 1. Shared Chrome: `RecommendationSideNav`

Used on ALL 5 pages, inside a left `<aside>` (220px, border-r, full height).

| Element | Detail |
|---|---|
| Nav (5 items) | Recommendations(MessageSquareQuote), Testimonials(MessagesSquare), Endorsements(BadgeCheck), Mentors(UserRoundCheck), Peers(UsersRound) — `active` prop highlights current page |
| Layout | `grid-cols-2 sm:grid-cols-5 lg:grid-cols-1` — horizontal scroll pills on mobile, vertical list on desktop |
| Active style | primary border + bg + glow |

### "Want to recommend?" card (on every page, desktop only `hidden lg:block`)

| Element | Detail |
|---|---|
| Icon | Handshake, primary |
| Title | "Want to recommend?" |
| Body | "Know me or worked with me? I'd love your recommendation." |
| CTA | "Write a Recommendation →" button → **`mailto:alex@example.com?subject=Professional recommendation`** |

**Backend requirement:** replace mailto with `POST /recommendations` (auth-required). Flow: click → if no session, redirect `/login?next=/recommendations/new`; if session, open recommendation form (name prefilled from profile, fields: quote, category, optional link). On submit → `status=pending` → admin approves → appears in feeds.

---

## 2. Page: Recommendations — `/recommendations`

### 2.1 Header block (2-col: title left, featured cards right)

| Element | Detail |
|---|---|
| Eyebrow | "PROFESSIONAL NETWORK" |
| H1 | "Recommendations & **Endorsements**" (gradient span) |
| Subtext | "Kind words from amazing people I've worked with and learned from." |

### 2.2 Featured recommendations (2 cards, right column)

Large cards: 56px portrait, blockquote, name + role, LinkedIn icon (decorative).

| name | role | quote |
|---|---|---|
| Arjun Sharma | Senior Software Engineer @ Google | "An exceptional developer with strong problem-solving skills and deep understanding of AI and full-stack development. Highly recommended!" |
| Sarah Johnson | Engineering Manager @ Microsoft | "He consistently delivers high-quality work, learns fast, and brings great ideas to the table. A future leader in tech!" |

→ `is_featured` flag on recommendation records; featured = curated by admin.

### 2.3 "All Recommendations" section

| Element | Detail | Data |
|---|---|---|
| Section title | "All Recommendations" | static |
| Filter pills (4) | All(4), Work, Projects, Mentors — with live counts | `category` field: `'Work'|'Projects'|'Mentors'` — counts computed client-side from array; backend should return counts |
| Sort toggle | "Most Recent" ↔ "Oldest First" button | sorts by `date` — **current logic is buggy/inverted** (concatenates reversed+normal); backend should do `sort=date_desc|date_asc` param |
| Cards grid | `sm:2col → 2xl:4col`, min-h-52 | see card anatomy |

**Recommendation card anatomy:** circular 40px portrait, name, `{role} @{company}`, quote (flex-1), footer = date + LinkedIn icon.

| name | role | company | category | date |
|---|---|---|---|---|
| Rizwan Ahmed | Tech Lead | Upwork | Work | May 12, 2024 |
| David Kim | AI Engineer | OpenAI | Projects | Apr 28, 2024 |
| Maria García | Product Manager | Spotify | Projects | Apr 15, 2024 |
| Karan Patel | CTO | TechFlow | Mentors | Mar 30, 2024 |

### 2.4 Endorsements strip (bottom card)

"Endorsements" title + 5 skill rings (2-col → 5-col): Problem Solving 98%, AI & ML 96%, Full Stack Development 97%, Clean Code 95%, Teamwork 96%.

→ Same data as `/endorsements` page but top-5 only. **Single `endorsements` aggregate endpoint should serve both.**

---

## 3. Page: Testimonials — `/testimonials`

Long-form variant of recommendations.

| Element | Detail |
|---|---|
| H1 | "Client & Team **Testimonials**" |
| Subtext | "Longer, in-depth words from managers, clients, and collaborators..." |
| Cards (4, 2-col grid) | 48px circular portrait, name, role, **5-star rating row**, long blockquote, date + LinkedIn icon |

| name | role | rating | date |
|---|---|---|---|
| Sarah Johnson | Engineering Manager @ Microsoft | 5 | Jun 2024 |
| Arjun Sharma | Senior Software Engineer @ Google | 5 | May 2024 |
| Maria García | Product Manager @ Spotify | 5 | Apr 2024 |
| David Kim | AI Engineer @ OpenAI | 5 | Mar 2024 |

**Data model — `testimonials`:** `{ id, author_name, author_role, author_company?, author_avatar_url, rating (1-5), body (long-form), created_at, status }`. Distinct from `recommendations` (short quotes + category) — or unify with `type: 'recommendation'|'testimonial'` + `body_length`/rating optional. **Recommend separate tables** — different shapes (rating + long text vs category + short quote).

---

## 4. Page: Endorsements — `/endorsements`

Skill endorsement percentages with SVG ring visualization.

| Element | Detail |
|---|---|
| H1 | "Skill **Endorsements**" |
| Subtext | "Skills my colleagues, mentors, and peers have endorsed me for — ranked by endorsement strength." |
| Cards grid | 1→2→3→4 cols; each: skill label, "{n} endorsements" (BadgeCheck icon), ring with % |

10 skills (label, %, endorsers):

| Skill | % | Endorsers |
|---|---|---|
| Problem Solving | 98 | 42 |
| Full Stack Development | 97 | 38 |
| AI & ML | 96 | 35 |
| Teamwork | 96 | 33 |
| Clean Code | 95 | 31 |
| Communication | 95 | 30 |
| React & TypeScript | 94 | 29 |
| System Design | 93 | 27 |
| Mentorship | 92 | 24 |
| DevOps & CI/CD | 90 | 21 |

**Data model — `endorsements`:** `{ id, skill_name (or skill_id → skills table), score (0-100), endorsement_count, updated_at }`. Endorsement = a user vouching for a skill — needs `skill_endorsements` join table `{endorser_id, skill_id, created_at}` if real endorsement actions are wanted; the % is likely `avg(rating)` or weighted score. **Gap:** no UI to actually endorse — read-only display. If users should endorse: `POST /endorsements/:skill` auth-required, one per user per skill.

---

## 5. Page: Mentors — `/mentors`

| Element | Detail |
|---|---|
| H1 | "My **Mentors**" |
| Subtext | "The people whose guidance shaped how I build, lead, and keep learning." |
| Cards (3, stacked) | 80px portrait left, right: name, role, LinkedIn icon, chips row, body text, quote blockquote |

Card anatomy detail:
- Chips: "Mentor since {year}" (GraduationCap, primary) + `{focus}` tag (border)
- Body: long text
- Quote: italic, primary left border

| name | role | since | focus |
|---|---|---|---|
| Karan Patel | CTO @ TechFlow | 2021 | Engineering leadership & system design |
| Sarah Johnson | Engineering Manager @ Microsoft | 2022 | Career growth & communication |
| David Kim | AI Engineer @ OpenAI | 2023 | Applied AI & machine learning |

**Data model — `mentors`:** `{ id, name, role, company?, avatar_url, mentor_since (year), focus_area, bio/text, quote, linkedin_url?, sort_order, status }` — admin-managed (mentors are curated, not user-submitted).

---

## 6. Page: Peers — `/peers`

| Element | Detail |
|---|---|
| H1 | "Peers & **Collaborators**" |
| Subtext | "Engineers, designers, and product people I've built things with — and who vouch for the work." |
| Cards grid (3-col) | 40px circular portrait, name, role, LinkedIn icon, quote (flex-1), footer "{n} projects together" (UsersRound icon) |

| name | role | projects | quote |
|---|---|---|---|
| Rizwan Ahmed | Tech Lead @ Upwork | 6 | "Great communication, clean code, and strong ownership." |
| David Kim | AI Engineer @ OpenAI | 4 | "Impressive AI integration skills..." |
| Maria García | Product Manager @ Spotify | 3 | "Creative, proactive and an excellent team player." |
| Sarah Johnson | Engineering Manager @ Microsoft | 5 | "He consistently delivers high-quality work and learns fast." |
| Arjun Sharma | Senior Software Engineer @ Google | 7 | "An exceptional developer with strong problem-solving skills." |
| Karan Patel | CTO @ TechFlow | 2 | "A passionate builder who turns complex ideas into real-world solutions." |

**Data model — `peers`:** `{ id, name, role, company?, avatar_url, projects_together (count), quote, linkedin_url?, sort_order, status }` — admin-managed.

**Note:** peers overlap heavily with recommendation authors (same names: Rizwan, David, Maria, Sarah, Arjun, Karan appear across recommendations/testimonials/mentors/peers). Consider a shared `people`/`contacts` table with `person_id` FK across all four content types to avoid duplicate person records.

---

## 7. Backend Endpoints Needed

### Public reads

```
GET /recommendations?category=&sort=&page=     → { items[], counts{all,work,projects,mentors}, featured[] }
GET /recommendations/featured                   → top curated quotes (or included above)
GET /testimonials                                → [{id,author_name,role,avatar,rating,body,date}]
GET /endorsements                                → [{skill,score,endorser_count}] sorted desc
GET /mentors                                     → [{id,name,role,avatar,since,focus,text,quote}]
GET /peers                                       → [{id,name,role,avatar,projects_together,quote}]
```

### Authenticated writes

```
POST /recommendations          → auth required; { quote, category, optional_url? }
                                → creates status='pending' (admin moderation)
GET  /me/recommendations       → user's own submissions + status
```

### Admin CRUD + moderation

```
GET/POST/PUT/DELETE /admin/recommendations
GET/POST/PUT/DELETE /admin/testimonials
GET/POST/PUT/DELETE /admin/mentors
GET/POST/PUT/DELETE /admin/peers
GET/PUT           /admin/endorsements/:skill   → adjust score/count
POST              /admin/recommendations/:id/approve|reject
```

---

## 8. Data Relationships

```
recommendations.tsx (hub)
├── featured[] ──► is_featured recommendations (admin-curated)
├── recommendations[] ──► category filter (Work/Projects/Mentors) + date sort
├── endorsements strip (top 5) ──► SAME source as /endorsements page
└── "Want to recommend?" card ──► POST /recommendations (auth-gated)

testimonials.tsx ──► long-form quotes w/ star ratings (separate entity)
endorsements.tsx ──► skill scores + counts (aggregate entity)
mentors.tsx      ──► curated mentor profiles (admin-managed)
peers.tsx        ──► curated collaborator profiles (admin-managed)

Shared: RecommendationSideNav + "Want to recommend?" card on ALL 5 pages
Overlap: same people appear across all content types → shared `people` dimension recommended
```

---

## 9. Gaps & Recommendations

| Gap | Severity | Recommendation |
|---|---|---|
| "Write a Recommendation" is a `mailto:` link | 🔴 Critical | Build auth-gated submission: redirect to login if unauthenticated, form if signed in, `POST /recommendations` → pending moderation |
| No way for users to actually endorse skills | 🟠 High | Add `POST /endorsements/:skill` (one per user) if endorsements should be interactive; otherwise label as curated scores |
| Sort toggle logic buggy (reverses+concatenates) | 🟠 High | Server-side `sort` param; fix frontend to use it |
| Filter counts computed client-side | 🟡 Medium | Return facet counts from API |
| Same people duplicated across 4 content types | 🟠 High | Shared `people`/`persons` table; content tables FK to it |
| Portraits are 4 reused stock photos | 🟡 Medium | `avatar_url` field per person; allow upload via admin |
| LinkedIn icons are decorative (no links) | 🟡 Medium | Add `linkedin_url` field; render as real links |
| No pagination on any list | 🟡 Medium | Add cursor pagination for scale |
| No admin UI exists for any of this | 🔴 Critical | Build admin CRUD screens for all 5 content types + moderation queue |
| Recommendations have no verification ("worked with me" is honor system) | 🟢 Low | Optional: link recommender's profile; show "Verified collaborator" badge if they share a project |
| Endorsements % source unclear | 🟡 Medium | Define formula (avg rating? count-weighted?) and document |
| No structured data (Person/Review schema) | 🟢 Low | Add JSON-LD Review/Person markup for SEO rich results |
