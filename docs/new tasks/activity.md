# Feature: Activity Center

> **What it is:** The member's personal timeline — a searchable, filterable feed of everything they read, wrote, liked, commented on, followed, and earned across the platform. Lives at `/account/activity` inside the Account area.
>
> **Live URL:** https://craftfolio-storyforge.lovable.app/account/activity
>
> **Source files:**
> - Route: `src/routes/account.activity.tsx`
> - Shared chrome: `src/components/account/account-shell.tsx` (sidebar nav + `AccountCard`)
> - Related: `src/routes/account.index.tsx` (Overview — links "View all →" here), `src/routes/account.notifications.tsx` (sibling feed), `src/routes/blog.dashboard.tsx` (parallel activity concepts)

---

## 1. What This Feature Is For

The Activity Center answers: **"What have I done on this platform lately?"** It aggregates signals from every other feature — blog reading, blog writing, AI studio usage, and community social actions — into one chronological timeline grouped by day, with search and category filters, plus two summary widgets (7-day trend chart, activity-type breakdown).

It is the **write-side mirror of the reader dashboard's activity feed** (`/blog/dashboard` → Recent Activity / Comments / Notifications sections) but broader: it covers reading AND writing AND AI AND community, not just blog engagement.

---

## 2. Page Layout

```
┌─────────────────────────────────────────────────────────────┐
│ Account sidebar (shared shell — see §6)                     │
├─────────────────────────────────────────────────────────────┤
│ Header: "Your timeline" eyebrow + "Activity center" H1      │
│         + subtitle "Everything you read, wrote and shared"  │
│                                                             │
│ ┌─ 4 stat cards ──────────────────────────────────────────┐ │
│ │ Actions this week │ Articles read │ Posts published │    │ │
│ │ Community replies │                                            │ │
│ └──────────────────────────────────────────────────────────┘ │
│                                                             │
│ ┌─ Main column (1.5fr) ────────┐ ┌─ Right rail (.5fr) ────┐ │
│ │ Search input + 5 filter pills│ │ Activity trend (7-day  │ │
│ │                              │ │ bar chart)             │ │
│ │ Timeline grouped by day:     │ │                        │ │
│ │  TODAY                      │ │ Top activity types:    │ │
│ │   • event cards...          │ │  Reading 62%            │ │
│ │  YESTERDAY                  │ │  Community 24%          │ │
│ │   • event cards...          │ │  Writing 9%             │ │
│ │  THIS WEEK                  │ │  AI studio 5%           │ │
│ │   • event cards...          │ └────────────────────────┘ │
│ └──────────────────────────────┘                           │
└─────────────────────────────────────────────────────────────┘
```

Responsive: stat cards 2-col → 4-col on xl; main grid stacks on small screens.

---

## 3. Feature-by-Feature Breakdown

### 3.1 Header

| Element | Detail |
|---|---|
| Eyebrow | "Your timeline" — uppercase, primary color, letter-spaced |
| H1 | "Activity center" — font-display, 3xl bold |
| Subtitle | "Everything you read, wrote and shared, grouped by day." |
| SEO meta | Title "Activity Center — DevPortfolio Account", description "A searchable timeline of everything you read, wrote, liked and published across the developer community." |

### 3.2 Stat Cards (4)

Row of 4 cards above the feed. Each = big number + small label.

| Card | Value (mock) | What it counts | Data source |
|---|---|---|---|
| Actions this week | 142 | Total activity events in last 7 days | `activity_events` count where `created_at >= now-7d` |
| Articles read | 38 | Posts the user opened/finished reading | reading events (blog `reading_history` / view events) |
| Posts published | 6 | Posts by this user reaching `status=published` | `posts where author_id=me AND status=published`, period-scoped |
| Community replies | 24 | Comments/replies the user posted | `comments where author_id=me` |

**Backend:** `GET /account/activity/stats?period=week` → 4 counts. These are period-scoped aggregates — the "this week" label implies a time window param.

### 3.3 Search

- Input with Search icon, placeholder "Search your activity".
- Filters events client-side by `title + meta` substring match (case-insensitive).
- **Backend:** `GET /account/activity?q=...` — should search event title + meta server-side for scale.

### 3.4 Filter Pills (5)

| Pill | `type` value | Matches events of type |
|---|---|---|
| All activity | `all` | everything |
| Reading | `reading` | finished reading, saved to reading list |
| Writing | `writing` | published posts, earned badges(?), draft milestones |
| Community | `social` | likes, replies, follows |
| AI studio | `ai` | AI-generated drafts, studio actions |

Single-select; active pill gets primary border/background. Combined with search (AND logic).

**Backend:** `GET /account/activity?type=reading|writing|social|ai&q=...`

### 3.5 Timeline Feed

Events are **grouped by day-bucket** (`group` field: "Today", "Yesterday", "This week") — rendered as labeled sections, each a vertical list with a left border line and dot markers.

Each event card contains:

| Element | Detail | Example |
|---|---|---|
| Icon chip | 9×9 rounded square, primary/10 bg, type-specific icon | BookOpen, Heart, Bot, PenLine, MessageSquare, UserPlus, Star |
| Title | Event headline, semibold | "Finished reading "Modern React Patterns"" |
| Meta | Secondary line — context/detail | "14 min read · System Design" |
| Timestamp | Right-aligned, small, muted | "08:42", "Mon 20:02" |
| Dot marker | Small primary dot on the timeline spine | decorative |

**Event types and their icons:**

| Type | Icon | Example events (from mock data) |
|---|---|---|
| `reading` | BookOpen | "Finished reading X" (with read duration + category), "Saved X" (added to Reading list) |
| `writing` | PenLine / Star | "Published X" (with view count), "Earned the Consistent Reader badge" |
| `social` | Heart / MessageSquare / UserPlus | "Liked X" (with author), "Replied to {name}" (on article), "Followed {name}" (with role) |
| `ai` | Bot | "AI studio generated a draft" (with draft title) |

**Mock events (8 seed rows):**
1. Finished reading "Modern React Patterns" — 14 min read · System Design — Today 08:42
2. Liked "Scaling APIs without the complexity" — by Daniel Okafor — Today 07:15
3. AI studio generated a draft — "Edge caching for React apps" — Today 06:03
4. Published "Designing resilient AI workflows" — 2.1K views in 24 hours — Yesterday 19:26
5. Replied to Sarah Chen — on "A practical guide to vector databases" — Yesterday 16:10
6. Followed Maya Adeyemi — Platform engineer — Yesterday 11:48
7. Saved "Observability for small teams" — Added to Reading list — This week Mon 20:02
8. Earned the Consistent Reader badge — 15-day streak — This week Sun 09:30

**Empty state:** "No activity matches that search." (centered, muted)

**Backend data model — `activity_events`:**
```ts
{
  id: string;
  user_id: string;
  type: 'reading' | 'writing' | 'social' | 'ai';
  icon_hint?: string;          // or derive icon from type+subtype
  title: string;               // rendered headline (may contain quoted titles)
  meta: string;                // secondary context line
  group: string;               // 'Today' | 'Yesterday' | 'This week' | date — better: store timestamp, compute group server-side
  actor_id?: string;           // for social events (who liked/followed/replied)
  target_type?: 'post' | 'comment' | 'user' | 'draft';
  target_id?: string;          // deep-link target
  created_at: timestamp;       // source of truth for grouping + display time
}
```

**Better design:** store `created_at` and compute day-groups server-side rather than a `group` string. Add `subtype` (finished_reading, saved, published, badge_earned, liked, replied, followed, ai_draft) for icon selection and filtering.

### 3.6 Right Rail — "Activity trend"

- Card title "Activity trend" + action label "Last 7 days".
- Bar chart: 7 vertical bars (heights 42,68,51,88,60,96,74%), primary/70 → primary on hover, day-letter labels below (W T F S S M T — note: mock labels are wrong-ish, should be actual weekday initials).
- **Backend:** `GET /account/activity/trend?days=7` → `[{date, count}]`. Counts = total events per day.

### 3.7 Right Rail — "Top activity types"

- Card title "Top activity types".
- 4 rows: label + percentage + horizontal progress bar (primary fill).
- Mock: Reading 62%, Community 24%, Writing 9%, AI studio 5%.
- Percentages should sum to 100 — they're the distribution of the same events shown in the feed.
- **Backend:** `GET /account/activity/breakdown?period=...` → `[{type, pct}]` or compute from event counts.

---

## 4. How Activity Relates to Other Features

This is the key section — every event type is **produced by another feature**:

| Activity event | Produced by | Data written |
|---|---|---|
| "Finished reading X" / "Saved X" | Blog article page (`/blog/$postId`) — view tracking + bookmark | `reading_history`, `post_stats_daily.views` |
| "Liked X" | Blog post card / article reaction rail | `reactions(type=like)` |
| "Published X" | Blog Studio editor publish / AI pipeline | `posts(status=published)` |
| "AI studio generated a draft" | Blog Studio generate page | `ai_jobs` completion |
| "Replied to {name}" | Blog comments composer | `comments(parent_id)` |
| "Followed {name}" | Follow buttons (post cards, author cards, profile) | `follows` |
| "Earned badge" | Achievement system (reading streak, etc.) | `achievements` |

**Feed into other features:**
- Account Overview (`/account`) "Recent activity" card shows a subset with "View all →" linking HERE.
- Notifications center (`/account/notifications`) is the **inverse** feed — events ABOUT you (others' actions on your content) vs. Activity = events BY you.
- Blog dashboard (`/blog/dashboard`) has its own activity/notifications sections — overlapping concepts that should share the same `activity_events`/`notifications` tables.
- Activity trend + top types could feed gamification (level/XP on Account Overview — "LEVEL 12, XP 8,450" is currently static).

**Suggested unified model:** one `activity_events` table powers this page; `notifications` is a separate table for inbound events. Both derive from the same underlying actions (reactions, comments, follows, posts, ai_jobs) — consider generating activity rows via DB triggers or application-level event writes on each action.

---

## 5. Backend Endpoints Needed

```
GET /account/activity?type=&q=&cursor=&limit=   → paginated events grouped by day
GET /account/activity/stats?period=week          → { actions, articles_read, posts_published, community_replies }
GET /account/activity/trend?days=7               → [{ date, count }] for bar chart
GET /account/activity/breakdown                  → [{ type, count, pct }] for top-types widget
```

Pagination: feed currently shows all loaded events — needs cursor-based pagination ("load more") for real usage.

---

## 6. Shared Account Shell (context for this page)

`AccountShell` wraps all `/account/*` pages:

- **Left sidebar** (sticky): user avatar + name + @username header; nav = Overview, Notifications (with unread badge "4"), Activity, Settings; "Destinations" section linking OUT to Public profile (`/u/alexbuilds`), Blog dashboard, AI writing studio; "Profile 84% complete" progress widget linking to Settings.
- **`AccountCard`** component: titled card used by Activity, Notifications, Settings, Overview.

Activity page sits inside this shell — it does NOT render its own sidebar.

---

## 7. Gaps & Recommendations

| Gap | Recommendation |
|---|---|
| Events are hardcoded, no pagination | Add cursor pagination + "Load more" |
| `group` is a display string | Store `created_at`, compute Today/Yesterday/This week/date buckets server-side |
| Writing filter includes badge events | Badge earning is arguably "system"/gamification — consider a 5th type or fold into writing deliberately |
| No event deep-links | Event cards aren't clickable — add `target_type`/`target_id` so "Liked X" links to the post, "Published X" links to editor/public post |
| Chart day labels wrong | Mock uses W,T,F,S,S,M,T — should be real weekday initials for the last 7 days |
| Stats cards not period-linked | "This week" hardcoded in label — wire to same period param as trend chart |
| Overlap with blog dashboard activity | Unify: blog dashboard sections (Recent Activity, Comments, Notifications) and this page should read the same event store |
| No real-time updates | Consider SSE/polling for live activity (optional) |
