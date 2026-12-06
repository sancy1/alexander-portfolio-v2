# Feature: Portfolio Search

> **What it is:** A site-wide search page at `/search` — filterable, categorized search across the portfolio's projects, blog posts, skills, experience, pages, and technologies. Currently a **client-side filter over a hardcoded 8-item index**. The UI advertises a global `⌘K / Ctrl+K` shortcut, but the handler only exists on this page.
>
> **Live URL:** https://craftfolio-storyforge.lovable.app/search
>
> **Source files:**
> - Route: `src/routes/search.tsx` (single file — page + data + chrome)
> - Link targets that exist: `/projects/$projectId`, `/blog/$postId`, `/skills`, `/experience`, `/recommendations`, `/career-matrix`, `/ai-agent`, `/blog/dashboard`
> - **No `src/lib/` data layer** — search index is a hardcoded `items` array.

---

## 0. Critical Findings (READ FIRST)

| # | Finding | Severity |
|---|---|---|
| 1 | **Search index is hardcoded** — 8 items in a `const items` array inside `search.tsx`. It does NOT actually search projects, blog posts, skills, etc. — it searches a static list that must be manually kept in sync. | 🔴 Critical |
| 2 | **Two broken links in the index:** `AI Weather RAG Agent` → `/projects/ai-weather-rag-agent` but the real slug is `ai-weather-rag`; `Journey to Becoming an AI Engineer` → `/blog/journey-to-becoming-an-ai-engineer` but **no such post id exists** in `blog.tsx`. | 🔴 Critical |
| 3 | **⌘K shortcut is NOT global.** The keydown listener lives inside the `PortfolioSearch` component — it only works while on `/search` (and merely focuses the input; it does not navigate from other pages). The "Quick Tip" claims "from anywhere" — false. | 🔴 Critical |
| 4 | **"Skills" filter returns 0 results** — no `SearchItem` has `category: "Skills"`. Sidebar "Skills" and top filter "Skills" are dead ends. | 🟠 High |
| 5 | **"Technologies" category has 1 item** (DevOps → `/skills`) and badge renders "Page" anyway. | 🟠 High |
| 6 | **"Recently Viewed" is hardcoded** — 4 static links, not actual browsing history. | 🟠 High |
| 7 | **Badge label logic collapses categories** — only Projects→"Project" and Blog→"Blog" get distinct badges; Skills/Experience/Pages/Technologies all display "Page". | 🟡 Medium |
| 8 | **No pagination, no keyboard navigation, no analytics, no recent-search history.** | 🟡 Medium |

---

## 1. Route Map

Single route — no children:

| URL | Component | Purpose |
|---|---|---|
| `/search` | `PortfolioSearch` | Search UI + hardcoded index |

The page is reached via global nav ("Search" link) and is the target of the "Try the AI Agent" empty-state CTA → `/ai-agent` (separate feature).

---

## 2. Page Layout

Two-column grid: `lg:grid-cols-[220px_minmax(0,1fr)]` sidebar + main; inside main a nested `xl:grid-cols-[1fr_260px]` (results + right rail).

### 2.1 Left sidebar (`<aside>`)

| Element | Detail | Behavior |
|---|---|---|
| "Search" button (primary, highlighted) | Search icon + label | Focuses the search input (`inputRef.current?.focus()`) |
| Category nav (6 items) | All Pages(LayoutGrid), Projects(FolderKanban), Skills(Code2), Technologies(Boxes), Blog(FileText), Experience(BriefcaseBusiness), Recommendations(MessageSquareQuote) | Sets `category` state. **Mapping is lossy:** "All Pages"→`All`, "Recommendations"→`Pages` (not a real category) |
| Active style | `bg-accent text-foreground` | matches `category === itemCategory` |
| Grid layout | `grid-cols-2 sm:grid-cols-4 lg:grid-cols-1` | pills on mobile, vertical on desktop |
| "Quick Tip" card (desktop only, `mt-20`) | Lightbulb icon, "Quick Tip", "Use ⌘K / Ctrl+K to open portfolio search from anywhere." | static — see finding #3 |

### 2.2 Main column

| Element | Detail | Data |
|---|---|---|
| H1 | "Search anything in my portfolio..." | static |
| Search input bar | Search icon + input + "Press ⌘K to focus" hint (sm+); glowing primary border, `focus-within` ring | `query` state; placeholder "Type to search..." |
| Category filter pills (7) | All, Projects, Blog, Skills, Experience, Pages, Technologies — `variant=default` when active | Sets `category`; **note: sidebar has 7 items but only 6 unique categories** (Recommendations→Pages duplicates) |
| "Top Results" header | title + `{n} result(s)` count | `results.length` |
| Results list | bordered card, rows divided by border-b | filtered `items` |
| Empty state | Search icon + "No matching results" + "Try another phrase or ask the AI Agent." | when `results.length === 0` |
| AI Agent CTA bar | "Can't find what you're looking for?" + "Try the AI Agent →" → `/ai-agent` | static link |

### 2.3 Right rail (260px, `xl` only)

| Card | Content | Behavior |
|---|---|---|
| **Popular Searches** | 5 hardcoded strings: "React projects", "AI projects", "Deployment setup", "Blog articles", "System architecture" | Click → `chooseSearch(term)`: sets `query=term`, resets `category="All"`, refocuses input |
| **Recently Viewed** | 4 hardcoded links: Tech Stack Deep Dive(`/skills`), AI Blog Admin Panel(`/blog/dashboard`), Professional Experience(`/experience`), Recommendations(`/recommendations`) | Static links — NOT real history |

---

## 3. Search Logic (verbatim)

```ts
type Category = "All" | "Projects" | "Blog" | "Skills" | "Experience" | "Pages" | "Technologies";

type SearchItem = {
  title: string;
  description: string;
  category: Exclude<Category, "All">;
  to: "/projects/$projectId" | "/blog/$postId" | "/skills" | "/experience"
    | "/recommendations" | "/career-matrix" | "/ai-agent";
  params?: { projectId: string } | { postId: string };
  icon: ComponentType;   // Lucide icon — frontend-only
};
```

**Filter:** `category === "All" || item.category === category` AND `title + description + category` contains `query` (lowercase substring). Client-side `useMemo`, no debounce, no server call.

**Keyboard:**
- `⌘K`/`Ctrl+K` → `preventDefault` + focus input (only while on page)
- `Escape` while input focused → clears query + blurs

**Result row anatomy:** 36px icon tile (primary tint) + title + truncated description + category badge (`Project`/`Blog`/`Page` only — see finding #7). Whole row is a `Link`.

### 3.1 Hardcoded index (all 8 items)

| title | category | links to | status |
|---|---|---|---|
| AI Weather RAG Agent | Projects | `/projects/ai-weather-rag-agent` | 🔴 **broken slug** (real: `ai-weather-rag`) |
| AI Blog Assistant | Projects | `/projects/ai-blog-assistant` | ✓ |
| Backend & API Services | Pages | `/career-matrix` | ✓ |
| DevOps & Deployment Infrastructure | Technologies | `/skills` | ✓ (badge shows "Page") |
| Journey to Becoming an AI Engineer | Blog | `/blog/journey-to-becoming-an-ai-engineer` | 🔴 **no such post** |
| Professional Experience | Experience | `/experience` | ✓ |
| Recommendations | Pages | `/recommendations` | ✓ |
| AI Portfolio Agent | Pages | `/ai-agent` | ✓ |

---

## 4. Data Model & Backend Design

### 4.1 What the index SHOULD contain

The search index must be **generated from the real data sources**, not hand-maintained. Each searchable entity maps to an existing feature's table:

| Search category | Source table/endpoint | Fields to index |
|---|---|---|
| Projects | `projects` (see features/projects.md) | name, desc, tags[], category, slug → `/projects/{slug}` |
| Blog | `posts`/`blog_posts` | title, excerpt, tags, slug → `/blog/{slug}` |
| Skills | `skills` (Career Matrix) | name, group → `/skills` or `/career-matrix` |
| Experience | `experience` records | role, company, body → `/experience` |
| Pages | static route registry | title, description → route path |
| Technologies | `skills` where group=tech or `tech_stack` | name → `/skills` |
| Recommendations | `recommendations`/`testimonials` | author names, quotes → `/recommendations` |

### 4.2 Recommended implementation

**Option A — dedicated search index (recommended):**
```
search_documents table:
{ id, entity_type ('project'|'post'|'skill'|'experience'|'page'|'tech'|'recommendation'),
  entity_id, title, description, category, url_path, params JSONB,
  keywords TEXT[] (tags + extra terms), popularity_score, updated_at }
```
Populated by DB triggers or an indexing job whenever source tables change. Single `GET /search?q=&category=&page=` endpoint returns ranked results + facet counts.

**Option B — federated query:** `GET /search` fans out to each feature's list endpoint and merges/ranks in the API layer. Simpler but slower; fine at current scale.

### 4.3 Endpoint contract

```
GET /search?q={query}&category={all|projects|blog|skills|experience|pages|technologies|recommendations}&limit=20
→ {
    results: [{ id, title, description, category, type_label ('Project'|'Blog'|'Page'|...),
                url, icon_key, rank_score }],
    total, facets: { projects: n, blog: n, ... }
  }

GET /search/popular                        → trending queries (admin-configurable or computed)
GET /search/recent?user=                   → real recently-viewed (see §5)
POST /search/events                        → { query, clicked_result_id?, category } analytics
```

`icon` must become an `icon_key` enum (frontend maps to Lucide) — same pattern as projects.

---

## 5. Missing Features to Build

| Feature | Current | Backend need |
|---|---|---|
| **Global ⌘K palette** | Only focuses input on `/search` | Mount a `CommandDialog` in root layout; `⌘K` anywhere → navigate to `/search?q=` or open palette with live results (`GET /search?q=` debounced) |
| **Recently Viewed (real)** | 4 hardcoded links | Track page views: `POST /search/events` or reuse Activity pipeline; `GET /me/recently-viewed` returns last N unique pages |
| **Popular Searches (dynamic)** | 5 hardcoded strings | Compute from `search_events` aggregation or admin-curated table |
| **Search analytics** | none | Log queries + clicks → powers "popular" + zero-result reporting |
| **"Skills" category content** | 0 items | Index `skills` table records as searchable items |
| **Debounce + loading state** | instant client filter | Debounce ~250ms, skeleton rows while fetching |
| **Keyboard navigation** | none | ↑/↓ through results, Enter to open, Esc to clear — standard search UX |
| **Pagination/infinite scroll** | none | `limit`/`cursor` params |
| **Zero-result suggestions** | static text | "Did you mean" fuzzy match + popular searches fallback |

---

## 6. Relationships

```
/search page
├── reads from ──► ALL content features (projects, blog, skills, experience, pages, recommendations)
│                    via search_documents index (recommended) or federated endpoints
├── "Try the AI Agent" CTA ──► /ai-agent (AI Portfolio Agent — separate feature, likely LLM-backed Q&A)
├── result links ──► /projects/{slug}, /blog/{postId}, /skills, /experience, /recommendations, /career-matrix
├── Recently Viewed ──► should read Activity/event pipeline (features/activity.md)
└── ⌘K global shortcut ──► should mount in __root.tsx (currently page-scoped — bug)
```

Search is the **discovery layer over every other documented feature** — its index must stay in sync with: Projects, Blog, Career Matrix (skills/experience/certifications), Recommendations, Community Record pages. Any new content type added elsewhere should auto-appear in search via the index.

---

## 7. Gaps & Recommendations

| Gap | Severity | Recommendation |
|---|---|---|
| Hardcoded 8-item index doesn't reflect real content | 🔴 Critical | Build `search_documents` index populated from source tables |
| Two broken links (wrong project slug, non-existent post id) | 🔴 Critical | Fix by generating index from real slugs — manual array will always drift |
| ⌘K not global despite UI claim | 🔴 Critical | Global command palette in root layout; ⌘K → `/search` or palette |
| "Skills" filter yields 0 results | 🟠 High | Index skills table; add Skills-category items |
| Recently Viewed is fake | 🟠 High | Real view-tracking via events API |
| Popular Searches hardcoded | 🟠 High | Aggregate from search analytics or admin table |
| Badge collapses 5 categories into "Page" | 🟡 Medium | Return `type_label` per item from API |
| Sidebar "Recommendations" maps to "Pages" | 🟡 Medium | Add real `recommendations` category or relabel |
| No debounce/loading/keyboard nav/pagination | 🟡 Medium | Standard search UX polish |
| No analytics on queries/clicks | 🟡 Medium | `POST /search/events` for zero-result + popularity data |
| Icon is React component | 🟡 Medium | `icon_key` enum from API |
| Search is English substring only | 🟢 Low | Consider Postgres `tsvector`/`pg_trgm` for fuzzy + relevance ranking |
