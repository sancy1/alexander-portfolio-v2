# Feature: Projects (Community Project Showcase)

> **What it is:** The public project portfolio — a filterable, paginated grid of projects at `/projects`, and a rich per-project detail/demo page at `/projects/{slug}`. Projects are **admin-created**; regular users only read. The detail page is designed as an interactive "Project Demo" experience with a section-jump sidebar, live-demo mock, capabilities, tech stack, and prev/next project navigation.
>
> **Live URLs:**
> - Listing: https://craftfolio-storyforge.lovable.app/projects
> - Detail: https://craftfolio-storyforge.lovable.app/projects/ai-weather-rag
>
> **Source files:**
> - Routes: `src/routes/projects.tsx` (layout + data), `src/routes/projects.index.tsx` (listing), `src/routes/projects.$projectId.tsx` (detail)
> - Components: `src/components/projects-sidebar.tsx`
> - **No `src/lib/` data layer exists** — all data is the hardcoded `projects` array inside `projects.tsx`. No server functions, no admin routes, no DB schema for projects.

---

## 1. Route Map

| URL | Route file | Component | Purpose |
|---|---|---|---|
| `/projects` | `projects.tsx` → `projects.index.tsx` | `ProjectsPage` inside `ProjectsSidebar` | Filterable project grid |
| `/projects/$projectId` | `projects.$projectId.tsx` | `ProjectDetail` | Single project demo page |

`projects.tsx` is a pass-through layout (`<Outlet />`) that also **exports the `Project` type and the `projects` array** — both leaf routes import from it. This file IS the database right now.

---

## 2. Data Model (current — hardcoded)

### 2.1 `Project` type (verbatim from `projects.tsx`)

```ts
export type Project = {
  slug: string;                                    // URL param, e.g. "ai-weather-rag"
  name: string;                                    // "AI Weather RAG Agent"
  icon: React.ComponentType<{ className?: string }>; // Lucide icon component — NOT serializable
  desc: string;                                    // short description
  tags: string[];                                  // tech tags shown as chips
  cat: Category;                                   // category union (see below)
  tab: "Featured" | "Personal" | "Experimental";   // grouping tab
  hue: string;                                     // Tailwind gradient classes e.g. "from-indigo-500/30 to-fuchsia-500/30"
  year: number;                                    // 2024 | 2023 | 2022
  featured?: boolean;                              // shows "Featured" badge on card
};
```

### 2.2 `Category` type (from `projects-sidebar.tsx`)

```ts
export type Category =
  | "All Projects"        // pseudo-category = no filter
  | "AI / ML"
  | "Web Application"
  | "Backend"
  | "Full Stack";
```

### 2.3 Current seed data (11 projects — UI counts claim 24)

| slug | name | cat | tab | year | featured | tags |
|---|---|---|---|---|---|---|
| ai-weather-rag | AI Weather RAG Agent | AI / ML | Featured | 2024 | ✓ | Next.js, LangChain, PostgreSQL |
| microservice-portfolio | Microservice Portfolio | Full Stack | Featured | 2024 | ✓ | React, Node.js, PostgreSQL |
| ai-blog-assistant | AI Blog Assistant | AI / ML | Personal | 2024 | | LangChain, OpenAI, PostgreSQL |
| code-explain-agent | Code Explain Agent | AI / ML | Experimental | 2024 | | Python, OpenAI, Streamlit |
| taskflow-pro | TaskFlow Pro | Full Stack | Personal | 2024 | | Next.js, Prisma, Tailwind |
| devops-toolkit | DevOps Toolkit | Backend | Personal | 2023 | | Docker, Bash, Python |
| shopease | ShopEase | Web Application | Personal | 2023 | | Next.js, Stripe, PostgreSQL |
| fittrack | FitTrack | Web Application | Personal | 2023 | | React Native, Firebase, Redux |
| devtools-cli | DevTools CLI | Backend | Experimental | 2022 | | Node.js, Commander.js |
| portfolio-v1 | Portfolio v1 | Web Application | Personal | 2022 | | Next.js, Tailwind CSS |
| neural-playground | Neural Playground | AI / ML | Experimental | 2024 | | Python, TensorFlow |

### 2.4 Backend translation notes

- `icon` is a React component — backend must store an **icon key/enum** (e.g. `"bot"`, `"cpu"`, `"globe"`) that the frontend maps to Lucide icons.
- `hue` is a Tailwind gradient string — backend should store **two color values** (e.g. `hue_from`, `hue_to`) or a preset gradient name; frontend maps to classes.
- `cat` and `tab` should be **foreign keys / enums**, not free strings — categories are meant to be admin-managed (see §7).
- `featured` duplicates `tab === "Featured"` partially — decide canonical source (recommend: `is_featured` bool + `visibility`/`type` enum for tab).

---

## 3. Page 1: Project Listing — `/projects`

### 3.1 Shared chrome: `ProjectsSidebar`

Wraps the listing page only (detail page has its OWN sidebar — see §4). Resizable, collapsible, mobile-drawer.

| Element | Detail | Behavior / Data |
|---|---|---|
| Eyebrow | "ALL PROJECTS" uppercase tracking | static |
| Title | "Explore My **Projects**" (Projects in primary) | static |
| Subtitle | "A collection of all my projects from real-world applications to experimental ideas." | static |
| Search input | placeholder "Search projects..." | Filters by `name + desc + tags[]` substring (client-side, case-insensitive). Controlled via `search`/`onSearchChange` props |
| "Categories" header + "Clear All" | Clear All resets category→"All Projects", search→"", year→"All Time" | resets all three filters |
| Category nav (5 items) | All Projects(24), AI / ML(6), Web Application(10), Backend(5), Full Stack(3) — each with icon chip + count badge | Click sets `category` filter. **Counts are hardcoded** — must come from `COUNT(*)` per category |
| Category icons | LayoutGrid, Cpu, Globe, Server, Layers | map to category records |
| "Year" dropdown | All Time, 2024, 2023, 2022, 2021 | Sets `year` filter; hardcoded year list — should be `SELECT DISTINCT year` |
| Collapse button | bottom of sidebar | Toggles 68px icon-only mode; NOT persisted (resets on reload — unlike profile sidebar) |
| Drag-resize handle | right edge, 220–380px range | Mouse drag; not persisted |
| Mobile | floating Menu button (top-left) opens drawer with same body; backdrop closes | `<lg` only |

### 3.2 Main content area

| Element | Detail | Data |
|---|---|---|
| Tab pills (4) | All(24), Featured(8), Personal(16), Experimental(6) — label + count badge | Filters `p.tab === tab`. **Counts hardcoded, don't match data** (array has 11 items). Counts must be computed per tab server-side |
| Sort dropdown | "Sort by:" + Latest/Oldest/A–Z/Z–A | Latest/Oldest sort by `year` only (no finer date — **gap**: need `created_at`/`published_at` for real "latest"); A–Z/Z–A by `name` |
| Project grid | `sm:2col → xl:3col`, gap-5 | 6 items per page |
| Empty state | "No projects match your filters." centered | when filtered list empty |
| Footer count | "Showing {from}-{to} of {total} projects" | computed from filtered list |
| Pagination | Prev/Next chevrons + numbered buttons, disabled at bounds, active page glows | PAGE_SIZE=6; resets to page 1 on any filter change |

### 3.3 `ProjectCard` (each grid item)

| Element | Detail | Data |
|---|---|---|
| Header block | h-40 gradient (`p.hue`), radial highlight overlay, centered icon (w-12) | `hue`, `icon` |
| "Featured" badge | top-left, orange→amber gradient, only if `p.featured` | `featured` |
| Name | font-semibold text-lg | `name` |
| Description | text-sm muted, line-clamp-2 | `desc` |
| Tag chips | flex-wrap, accent bg | `tags[]` |
| Footer | year (tabular-nums) left + "View ↗" link right → `/projects/$projectId` | `year`, `slug` |

### 3.4 Filter logic (verbatim behavior)

All filters AND together, applied in this order:
1. `tab !== "All"` → `p.tab === tab`
2. `category !== "All Projects"` → `p.cat === category`
3. `year !== "All Time"` → `String(p.year) === year`
4. `search` → `name || desc || tags[]` contains query (lowercase)
5. `sort` → year desc/asc or name localeCompare

**Backend:** `GET /projects?tab=&category=&year=&q=&sort=&page=&limit=6` → `{ items: ProjectCard[], total, page, totalPages, counts: { tabs: {...}, categories: {...} } }`. Counts for tabs/categories should be returned unfiltered-by-that-dimension (i.e. tab counts ignore tab filter but respect other filters — standard faceted search behavior; current UI shows static counts regardless).

---

## 4. Page 2: Project Detail / Demo — `/projects/$projectId`

### 4.1 Loader & routing

- Loader: `projects.find(p => p.slug === params.projectId)` → `notFound()` if missing.
- 404: "Project not found." + "← Back to Projects" link.
- SEO: title `"{name} — Project Demo | Alex Johnson"`, description = `desc`, og:type=article.
- **Prev/Next order = array order in `projects.tsx`** — backend needs a deterministic sort (e.g. `sort_order` column or same default ordering as listing).

### 4.2 Left sidebar ("Project Demo" nav)

Sticky sidebar (`top-14`, full height), **independent of `ProjectsSidebar`** — resizable 220–360px, collapsible to 72px, drag handle, NO mobile version (hidden below `lg` — mobile users get no section nav).

| Element | Detail | Behavior |
|---|---|---|
| Eyebrow | "PROJECT DEMO" uppercase | static, hidden when collapsed |
| Section nav (7 items) | Live Demo(Play), Features(Layers), How It Works(Workflow), Tech Behind(Cpu), Screenshots(Image), Architecture(Network), Use Cases(Lightbulb) | Click → `scrollIntoView` smooth to `#section-id` + sets active (gradient highlight). **No scroll-spy** — active state only changes on click, doesn't track scroll position (**gap**) |
| "Selected Project" card | eyebrow + project name + h-24 gradient icon block + "Change Project" button → `/projects` | `name`, `hue`, `icon` |
| Previous / Next | wrap-around links through `projects` array (prev = idx-1 mod len, next = idx+1 mod len) | `slug` of adjacent projects — collapsed mode shows only Previous |
| Collapse toggle | "Close"/"Open" button bottom | toggles 72px icon-only |
| Drag-resize | right-edge handle | 220–360px, not persisted |

### 4.3 Main content — CRITICAL FINDING

**Every section below renders IDENTICAL hardcoded content for ALL projects.** Only `project.name`, `project.desc`, `project.icon`, `project.hue` vary. The detail page is currently a single demo template (built for "AI Weather RAG Agent") shown for every slug. Backend MUST make all of this per-project data.

#### Section: Hero + Browser mock (`id="live-demo"`)

| Element | Detail | Currently |
|---|---|---|
| H1 | "Experience My Projects **In Action**" | static |
| Subtext | "Explore the live demo of my AI-powered projects. Interact, test features, and see how they work in real-time." | static |
| Badge row | 3 pills: "Live"(green), "Real-time Data"(blue), "Fully Functional"(purple) | static — should be per-project capability flags |
| Browser mock card | macOS-style chrome dots + fake app UI: sidebar icon rail (6 icons), project name as title, chat bubble "What's the weather like in Tokyo today?", weather result card (Tokyo, 24°C, humidity 63%, wind 12km/h, precip 10%) | **100% hardcoded weather demo** — needs per-project `live_demo` config (embed URL, screenshot, or interactive spec) |

#### Section: Try It Yourself + Capabilities (`#features` anchor on right card)

| Element | Detail | Currently |
|---|---|---|
| "Try It Yourself" panel | search-icon input (placeholder "Ask anything about weather...") + "Ask" button (Send icon) | **NO onClick/handler — completely non-functional.** Implies a per-project demo query endpoint (e.g. `POST /projects/:slug/demo/query`) — does not exist |
| "Capabilities" panel | 2×2 grid: Real-time Search, RAG Retrieval, Accurate Answers, Source Citations (each icon + label) | hardcoded — needs `features[]`/`capabilities[]` per project |

#### Section: Quick Demo Tour (`id="how"`)

4 numbered cards in grid: 1. Ask a Question / 2. AI Retrieves Data / 3. AI Generates Answer / 4. Sources & Citations — each with title + description.

→ Needs per-project `how_it_works[]` array: `{ step, title, description }`.

#### Section: Technologies (`id="tech"`)

"Technologies Powering This Project" — 7-col grid of icon+name chips: LangChain, OpenAI, FastAPI, PostgreSQL, Vector DB, Streamlit, Docker.

→ Needs per-project `tech_stack[]`: `{ name, icon?, category? }` — richer than card `tags[]` (these are showcase items with icons; consider `tech_stack` JSONB or separate table).

#### Sections: Screenshots / Architecture / Use Cases

All three are **"Coming soon" placeholder panels**:
- Screenshots: "Coming soon — visual walkthrough of the project UI."
- Architecture: "High-level system diagram and request lifecycle." (descriptive text, no content)
- Use Cases: "Real-world scenarios where this project shines." (descriptive text, no content)

→ Backend schema should reserve fields: `screenshots[]` (image URLs + captions), `architecture` (diagram URL or structured nodes/edges), `use_cases[]` ({title, description}).

---

## 5. Feature Relationships

```
Projects Listing (/projects)
├── ProjectsSidebar filters ──► categories[], years[], search, tabs[], sort
│                                all AND-combined, paginated (6/page)
├── ProjectCard "View" ──► /projects/$projectId?slug
│
Project Detail (/projects/$projectId)
├── loader: slug lookup ──► projects table (currently hardcoded array)
├── sidebar section nav ──► scroll-spy anchors (#live-demo, #features, #how, #tech, #screenshots, #architecture, #use-cases)
├── Selected Project card + Prev/Next ──► same projects ordering as listing
├── "Change Project" ──► back to /projects
│
Admin (NOT BUILT — required by spec)
└── CRUD projects + categories ──► feeds BOTH pages
     ├── categories table: name, icon, sort_order → sidebar nav + counts
     ├── projects table: all card fields + detail content JSONB
     └── tabs (Featured/Personal/Experimental): enum or admin-managed list
```

**Connections to other features:**
- Community Record profile pages show `content.projects` entries — SEPARATE data store (member's own portfolio entries vs. admin-curated showcase projects). Decide if they unify.
- Blog posts may reference projects; project detail could link to related posts (**not implemented**).
- "Try It Yourself" implies each project may have a live demo backend — per-project demo endpoints are project-specific and out of scope for the core API, but the platform needs a convention (e.g. `demo_url` field for embeds).

---

## 6. Backend Endpoints Needed

### Public (read-only — all users)

```
GET /projects?tab=&category=&year=&q=&sort=&page=&limit=
  → { items: ProjectCard[], total, page, totalPages,
      facets: { tabs: {all,featured,personal,experimental},
                categories: [{id,name,count}], years: [2024,...] } }

GET /projects/:slug
  → { project: { ...card fields, content: {
        live_demo: { type: 'embed'|'mock'|'none', url?, config? },
        badges: string[],
        capabilities: [{icon,label}],
        try_it: { enabled, placeholder, endpoint? },
        how_it_works: [{step,title,description}],
        tech_stack: [{name,icon}],
        screenshots: [{url,caption}],
        architecture: { diagram_url? | nodes/edges },
        use_cases: [{title,description}]
      } },
      prev: {slug,name}, next: {slug,name} }

GET /projects/categories          → [{id,name,icon,sort_order,count}]
```

### Admin-only (project creation — spec says admin creates, users read)

```
GET/POST/PUT/DELETE /admin/projects
GET/POST/PUT/DELETE /admin/projects/categories
POST /admin/projects/:id/preview   → draft preview before publish (optional)
```

Projects likely need `status: draft|published` so admin can stage content. Consider `published_at` for "Latest" sort (year alone is too coarse).

---

## 7. Gaps & Recommendations

| Gap | Severity | Recommendation |
|---|---|---|
| **Detail page shows identical content for every project** | 🔴 Critical | Move all section content into per-project `content` JSONB; current page is a single hardcoded template |
| **"Try It Yourself" input has no handler** | 🔴 Critical | Either implement per-project demo query proxy (`POST /projects/:slug/demo/query`) or remove until demo backends exist; add `demo_url`/`demo_config` field |
| **No admin CRUD exists** | 🔴 Critical | Build admin endpoints + UI; spec requires admin-only creation |
| **Counts are hardcoded & wrong** (24/8/16/6 vs 11 actual; category counts too) | 🟠 High | Compute facets server-side per filtered query |
| **Sort "Latest" uses only `year`** | 🟠 High | Add `published_at`/`created_at` timestamp for real recency sorting |
| **`icon` and `hue` are frontend-only values** | 🟠 High | Store icon key + color pair in DB; frontend maps to Lucide/Tailwind |
| **No scroll-spy on detail sidebar** | 🟡 Medium | Active section should track scroll position, not just clicks |
| **Detail sidebar hidden on mobile** | 🟡 Medium | Add mobile section nav (horizontal scroll chips or drawer) |
| **Sidebar width/collapse not persisted** | 🟡 Low | Match profile sidebar pattern (localStorage) |
| **Screenshots/Architecture/Use Cases are placeholders** | 🟡 Medium | Schema fields reserved; populate when content ready |
| **Categories hardcoded as union type** | 🟡 Medium | Make admin-managed table so new categories appear dynamically (user explicitly wants category creation) |
| **Tab counts don't respect other filters** | 🟡 Low | Decide faceted-count semantics; current UI shows static counts |
| **No project detail SEO per-project beyond name/desc** | 🟢 Low | Add og:image (screenshot), structured data (SoftwareApplication schema) |
| **Prev/Next order = array order** | 🟢 Low | Define canonical ordering (featured first? sort_order? published_at?) and return prev/next from API |
| **No related projects / backlinks to author profile** | 🟢 Low | Consider `author_id` → link to Community Record; related-by-category section |
