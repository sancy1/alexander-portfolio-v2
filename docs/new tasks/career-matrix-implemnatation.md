# Career Matrix — Comprehensive Design & Implementation Plan
**Feature:** Admin-Curated Professional Profile  
**Architecture:** Independent Backend Microservice  
**Access Model:** Admin-managed, Public Read-Only  
**Implementation Approach:** API-First, Contract-Driven, Incremental Delivery

---

# Part A — Feature Definition & Architectural Boundaries

## 1. Feature Overview

Career Matrix is an admin-managed professional profile service designed to present the site owner's professional identity, technical expertise, work history, resume, certifications, achievements, and ongoing learning activities.

It provides visitors with a structured way to explore the owner's professional qualifications and experience.

The feature consists of four primary frontend routes:

- `/career-matrix` — Professional expertise and technology matrix.
- `/resume` — Complete professional resume.
- `/experience` — Professional work history and career timeline.
- `/certifications` — Certifications, courses, workshops, achievements, and current learning activities.

### 1.1 Ownership and Access

**Administrator**
- Full CRUD permissions over Career Matrix-managed content.
- Creates and manages skills, skill groups, experience records, certifications, and learning goals.
- Updates resume-specific content through the existing profile-content management functionality.
- Controls publication status and content ordering where supported.

**Visitors / Regular Users**
- Read-only access.
- Can view published professional information.
- Can download or print the resume through the supported print functionality.
- Can follow external certification verification links.
- Cannot modify records or upload content.

### 1.2 Microservice Responsibility

Career Matrix is an independent service among the existing application services.

Its responsibilities include:

1. Serving professional profile information.
2. Organizing and presenting technical skills.
3. Presenting work experience and career progression.
4. Rendering the professional resume.
5. Presenting certifications and achievements.
6. Managing current learning activities.
7. Providing administrative content management endpoints.
8. Calculating and supplying accurate presentation statistics.

The service communicates with other application services through their exposed APIs.

It must not bypass service boundaries or independently reproduce information owned by another service.

### 1.3 Single-Source-of-Truth Rules

The existing Community Record remains the authoritative source for shared professional information.

| Information | Authoritative source |
|---|---|
| Resume summary and profile information | Community Record |
| Work experience | Community Record |
| Certifications | Community Record |
| Awards and achievements | Community Record |
| Contact information | Existing profile service |
| Profile portrait | Existing profile avatar |
| Professional skills matrix | Career Matrix skills resource |
| Learning goals | Career Matrix |
| Resume presentation | Career Matrix renderer |

Career Matrix must consume and present existing professional information rather than create competing versions of it.

Where Career Matrix needs richer presentation fields, extend the existing information contract without breaking existing consumers.

For example, experience records may support optional resume-specific bullet points while retaining the existing description used by Community Record.

The professional skills matrix is a separate concern because its grouped structure, visual marks, tones, and ordering are richer than the existing free-text technology tags.

Community Record may consume the structured skills resource later, but Career Matrix remains responsible for its presentation.

---

# Part B — Final Design Decisions

These decisions must be established before implementation to prevent inconsistent behavior across the four pages.

## 2. Navigation and Layout Decisions

### 2.1 One Shared Sidebar

Consolidate both existing sidebar implementations into one reusable `CareerSectionLayout`.

The hub page and all standalone pages must use the same navigation configuration and component.

Navigation items:

| Navigation | Destination | Status |
|---|---|---|
| Resume | `/resume` | Active |
| Experience | `/experience` | Active |
| Technology | `/career-matrix#technology` | Active |
| Certifications | `/certifications` | Active |

Awards, Learning Journey, and CTA are excluded from the sidebar because they currently have no complete page specifications.

Achievements remain accessible through the Certifications page's Achievements tab.

No speculative routes should be introduced.

### 2.2 Sidebar Behavior

Preserve the existing visual design and interactions:

- Collapsible sidebar.
- Collapsed width: 68px.
- Resizable width: 220–360px.
- Default width: 252px.
- Double-click resize handle to restore default width.
- Mobile drawer.
- Floating menu trigger.
- Active navigation highlighting.

Persist the sidebar's collapsed state and width using:

- `career.sidebar.collapsed`
- `career.sidebar.width`

Both values must remain consistent across the four routes.

### 2.3 Technology Navigation

The Technology item must navigate to the hub page and scroll to the actual skills section.

The destination container must have:

`id="technology"`

The anchor must work both when navigating from another page and when already on the hub page.

## 3. Resume Behavior

### 3.1 Download Resume

Correct the inconsistent button behavior:

- Hub page: Download Resume navigates to `/resume`.
- Resume page: Download Resume invokes `window.print()`.

The resume must support a clean two-page print layout.

A dedicated server-generated PDF endpoint is not required for this implementation.

### 3.2 Resume Data

Resume content must be assembled from the existing professional profile information.

The renderer must support:

- Profile identity and contact information.
- Professional summary.
- Core strengths.
- Work experience.
- Education.
- Technical skills.
- Certifications.
- Selected projects.
- Leadership and impact.
- Community contributions.

Optional information must not generate empty sections or placeholder values.

### 3.3 Experience Presentation

The same experience records must feed both the Experience page and Resume page.

The Experience page presents descriptive career timeline cards.

The Resume page presents concise bullet points.

Use optional `bullets[]` for resume-specific presentation. When unavailable, fall back to the existing description.

This avoids maintaining separate experience histories.

## 4. Statistics Rules

All statistics must be supplied by the backend using authoritative information.

Never hardcode calculated statistics in frontend components.

### Career Matrix

- Years of experience: calculated from valid experience periods.
- Technologies: count of active skills.
- Projects built: derived from the authoritative projects source.

### Experience

- Years of experience.
- Companies worked.
- Projects delivered, only when the source supports this calculation.

### Certifications

- Courses completed.
- Certifications obtained.
- Learning hours, only when recorded and verifiable.
- Skills acquired, only when supported by authoritative information.

The existing 100% Commitment statistic must not be presented as a calculated metric. It is not derivable from the documented experience records.

If a statistic cannot be accurately calculated, omit it rather than invent a value or display zero.

Statistics must be consistent across the application wherever they represent the same underlying measurement.

---

# Part C — API Contract Design

API contracts must be finalized before frontend implementation.

The frontend should be developed against these contracts using mock responses.

## 5. Public API Endpoints

### 5.1 Career Matrix Hub

`GET /career-matrix`

Response:

- `stats`
  - `years_experience`
  - `technologies_count`
  - `projects_count`
- `skill_groups[]`
  - `id`
  - `name`
  - `sort_order`
  - `skills[]`
    - `id`
    - `name`
    - `mark`
    - `tone`
    - `sort_order`

Only active and published skills and groups should be returned.

### 5.2 Resume

`GET /career-matrix/resume`

Response:

- `profile`
  - `name`
  - `title`
  - `avatar_url`
  - `location`
  - `email`
  - `phone` (optional)
  - `linkedin`
  - `github`
- `summary`
- `core_strengths[]`
- `experience[]`
- `education[]`
- `skills_lines[]`
- `certifications[]`
- `projects[]`
- `leadership[]`
- `community[]`
- `page2_footer`

The response must contain the complete information required to render both resume pages.

Optional contact fields must be omitted when unavailable.

### 5.3 Experience

`GET /career-matrix/experience`

Response:

- `stats`
  - `years`
  - `companies`
  - `projects`
- `jobs[]`

Each job must contain the shared ExperienceRecord structure.

The endpoint returns the complete published experience history in the configured display order.

### 5.4 Certifications

`GET /career-matrix/certifications`

Response:

- `stats`
  - `courses`
  - `certifications`
  - `hours`
  - `skills_acquired`
- `tabs[]`
- `items[]`
- `learning[]`

Each item must include its classification so the frontend can filter the appropriate category.

Learning activities must be returned independently from completed certifications and courses.

## 6. Shared API Record Contracts

### 6.1 ExperienceRecord

- `id`
- `role`
- `company`
- `period_start`
- `period_end`
- `location` (optional)
- `description`
- `bullets[]` (optional)
- `tags[]`
- `mark` (optional)
- `tone` (optional)
- `sort_order`

`period_end` must support an active employment period represented as `Present`.

### 6.2 CertificationRecord

- `id`
- `title`
- `issuer`
- `issued_date`
- `credential_url` (optional)
- `credential_id` (optional)
- `type`
- `mark` (optional)
- `tone` (optional)

Supported types:

- `certification`
- `course`
- `workshop`
- `achievement`

A missing credential URL must not produce a nonfunctional Verify button.

### 6.3 Skill

- `id`
- `name`
- `mark`
- `tone`
- `group`
- `sort_order`
- `is_active`

The `mark` must be a short label of no more than four characters.

The `tone` must use an approved preset key rather than raw styling classes.

Initial groups:

- Languages
- Frontend
- Backend
- Tools & DevOps

Custom groups should also be supported.

---

# Part D — Administrative API Requirements

## 7. Admin CRUD Endpoints

All administrative endpoints require authentication and administrator authorization.

### 7.1 Skills

`/admin/skills`

Supported operations:

- GET
- POST
- PUT
- DELETE

Responsibilities:

- Create skills.
- Edit names and visual marks.
- Assign skill groups.
- Set display ordering.
- Activate or deactivate skills.

### 7.2 Skill Groups

`/admin/skill-groups`

Supported operations:

- GET
- POST
- PUT
- DELETE

Responsibilities:

- Create groups.
- Rename groups.
- Change group ordering.
- Manage group availability.

Prevent deletion of a group while it still contains active skills unless those skills are reassigned or the operation explicitly handles them.

### 7.3 Experience

`/admin/experience`

Supported operations:

- GET
- POST
- PUT
- DELETE

Responsibilities:

- Create professional experience entries.
- Update existing roles and companies.
- Manage employment periods.
- Edit descriptions and resume bullet points.
- Manage technology tags.
- Configure presentation order.

Writes must update the existing authoritative experience information.

### 7.4 Certifications

`/admin/certifications`

Supported operations:

- GET
- POST
- PUT
- DELETE

Responsibilities:

- Create certifications.
- Create course records.
- Create workshop records.
- Manage achievement records.
- Assign the correct classification.
- Store credential verification URLs.
- Manage issuers and issue dates.
- Configure presentation order.

Updates must respect the existing ownership of certifications and achievements.

### 7.5 Learning Goals

`/admin/learning-goals`

Supported operations:

- GET
- POST
- PUT
- DELETE

Responsibilities:

- Add current learning activities.
- Update descriptions.
- Change status.
- Manage presentation icons and tones.
- Control ordering.

### 7.6 Resume Content Management

Resume-specific sections must use the existing profile-content management functionality.

Sections include:

- Summary.
- Education.
- Core strengths.
- Projects.
- Leadership and impact.
- Community contributions.

Do not introduce another independent write path for information already managed by Community Record.

---

# Part E — Frontend Design and Component Architecture

## 8. Shared Components

Build reusable components before implementing individual page content.

### 8.1 CareerSectionLayout

The single shared layout responsible for:

- Sidebar.
- Navigation.
- Active route highlighting.
- Collapse behavior.
- Resize interaction.
- Mobile drawer.
- Sidebar state persistence.
- Main content container.

### 8.2 Shared Presentation Components

Create reusable components for:

- Career page headers.
- Statistics cards.
- Skill group cards.
- Skill tiles.
- Experience timeline cards.
- Certification cards.
- Empty states.
- Loading skeletons.
- Error and retry states.

Avoid creating separate implementations of the same visual component for different pages.

### 8.3 Tone Mapping

Create one shared `toneMap` configuration.

It maps approved tone keys to frontend styling classes.

The same mapping must be used by:

- Skill tiles.
- Experience cards.
- Certification cards.
- Learning goal cards.

This prevents inconsistent colors and styling across the application.

---

# Part F — Individual Page Implementation

## 9. Career Matrix Hub — `/career-matrix`

### 9.1 Page Header

Preserve the existing content:

Eyebrow: MY EXPERTISE

Heading: Skills, Tools & Technologies

Description: Here are the technologies and tools I use to build robust, scalable and efficient solutions.

### 9.2 Resume CTA

The Download Resume button navigates to `/resume`.

### 9.3 Statistics

Render the three statistics from the API response.

Do not define the values in JSX.

Missing statistics should be omitted.

### 9.4 Skills Matrix

Render the four initial skill groups:

1. Languages.
2. Frontend.
3. Backend.
4. Tools & DevOps.

Each group contains its associated skill tiles.

The initial mock fixture should reproduce the documented 24 skills, six per group.

Each skill tile contains:

- Visual mark.
- Skill name.
- Preset tone.
- Hover elevation and subtle glow.

Groups and skills must be rendered dynamically from API data.

The implementation must not assume that there will always be exactly four groups or six skills per group.

---

## 10. Resume — `/resume`

### 10.1 Layout

Preserve the existing professional two-page resume design.

Page 1:

**Left column**
- Profile portrait.
- Name.
- Professional title.
- Contact information.
- Resume print action.
- Core strengths.

**Right content**
- Professional summary.
- Experience.
- Education.
- Skills.
- Certifications.

Page 2:

- Selected projects.
- Leadership and impact.
- Community contributions.
- Page number and contact footer.

### 10.2 Data Rendering

Every section must render from the resume API response.

Experience uses `bullets[]` when available and falls back to `description`.

Portrait uses `avatar_url`, with the existing local portrait as fallback only when the profile avatar is unavailable.

Optional contact information must not create empty rows.

### 10.3 Print Implementation

Use print-specific CSS.

Requirements:

- Hide the application sidebar.
- Hide navigation and non-resume buttons.
- Remove unnecessary dark application backgrounds.
- Use a clean white document background.
- Preserve typography and spacing.
- Force the intended page-one/page-two break.
- Avoid splitting important content blocks between pages.

The print preview must produce exactly two pages using the intended resume content.

---

## 11. Experience — `/experience`

### 11.1 Introductory Section

Eyebrow: MY JOURNEY

Heading: Work Experience

Description: My professional journey and the places where I've learned, grown and contributed.

### 11.2 Statistics

Render available experience statistics from the API.

Do not hardcode the original four statistics.

### 11.3 Experience Timeline

Preserve the existing vertical timeline design.

Each experience card contains:

- Company or role initials.
- Role title.
- Company name.
- Employment period.
- Description.
- Technology tags.

Use the shared ExperienceRecord contract.

The timeline must render all published experience records in the configured order.

The initial implementation fixture should reproduce the four documented jobs.

### 11.4 Footer

Preserve the existing:

"Building the next chapter" section with the Code2 icon.

---

## 12. Certifications — `/certifications`

### 12.1 Introductory Section

Eyebrow: MY LEARNING

Heading: Certifications & Achievements

Description: A collection of my certifications, courses and achievements.

### 12.2 Statistics

Render available statistics from the API.

Never substitute arbitrary hardcoded values for missing measurements.

### 12.3 Functional Tabs

Implement four actual filtering categories:

| Tab | Record type |
|---|---|
| Certifications | `certification` |
| Online Courses | `course` |
| Workshops | `workshop` |
| Achievements | `achievement` |

The selected tab must control the records displayed below it.

Do not render the same certification collection regardless of the selected tab.

### 12.4 Certification Cards

Each card displays:

- Icon or visual mark.
- Title.
- Issuer.
- Issue date.
- Verification action, when available.

The Verify action must only appear when `credential_url` exists.

It must open the actual credential verification destination.

Do not render dead buttons.

### 12.5 Empty States

When a selected category has no records, display a meaningful empty state.

The empty state should communicate that there are currently no published records in that category.

### 12.6 Currently Learning

Render the learning activities from the API.

Each item includes:

- Title.
- Description.
- Icon.
- Tone.
- Status.

The original four learning examples should be included in the initial mock fixtures.

---

# Part G — Step-by-Step Implementation Sequence

The implementation must follow the dependency order below.

Each step has a completion condition. Do not proceed with dependent work until the relevant foundation is working.

## Step 1 — Finalize Service Contracts

Define all public and administrative API contracts.

Create:

`src/types/career.ts`

Include:

- Skill.
- SkillGroup.
- ExperienceRecord.
- CertificationRecord.
- LearningGoal.
- ResumeResponse.
- CareerMatrixResponse.
- ExperienceResponse.
- CertificationsResponse.

Define the approved tone keys and certification types.

Confirm which fields are authoritative profile information and which are Career Matrix presentation fields.

**Completion criteria:**
- All contracts are defined.
- Types compile.
- Existing profile ownership is respected.
- No frontend page depends on hardcoded content.

## Step 2 — Build Mock Data Fixtures

Create:

`src/lib/mock/career.ts`

Provide mock responses matching the finalized API contracts.

Include:

- Four skill groups.
- Twenty-four initial skills.
- Four experience entries.
- Six certification records.
- Learning activities.
- Complete two-page resume content.
- Appropriate statistics.

Use realistic, internally consistent sample content.

Do not mix unrelated examples or introduce conflicting professional histories between pages.

**Completion criteria:**
- Every public API response has a matching fixture.
- All pages can consume the same shared record shapes.
- No page needs independently hardcoded professional records.

## Step 3 — Consolidate Sidebar and Navigation

Implement the shared `CareerSectionLayout`.

Create one navigation configuration.

Remove the duplicated inline sidebar from the hub page.

Ensure all four routes use the same layout.

Implement:

- Collapse.
- Resize.
- Double-click reset.
- Mobile drawer.
- Active route state.
- Local persistence.
- Technology anchor navigation.

Remove dead Awards, Learning Journey and CTA navigation entries.

**Completion criteria:**
- All four pages share identical navigation.
- Sidebar state persists across routes.
- Technology navigation reaches the correct section.
- No dead navigation items or nonexistent routes remain.

## Step 4 — Implement Shared Tone Mapping

Create:

`src/lib/career/toneMap.ts`

Map approved tone keys to styling classes.

Update skill, experience, certification and learning components to use the shared mapping.

Validate mark lengths and approved tone values at the administrative input boundary.

**Completion criteria:**
- All visual tone assignments use approved keys.
- No Career Matrix component depends on raw stored Tailwind classes.
- Invalid marks and tone values are rejected.

## Step 5 — Implement Shared Statistics Rendering

Create a reusable statistics presentation component.

Connect it to the API response structures.

Support omitted values.

Do not display `undefined`, `null`, or fabricated zero values.

Ensure the same statistic has the same meaning wherever displayed.

**Completion criteria:**
- Hub, Experience and Certifications no longer contain hardcoded calculated statistics.
- Missing statistics disappear cleanly.
- Displayed values match the underlying authoritative information.

## Step 6 — Implement Career Matrix Hub

Connect skill groups and skills to the hub page.

Implement:

- Page heading.
- Resume CTA.
- Statistics.
- Dynamic skill group cards.
- Dynamic skill tiles.
- Technology anchor.

**Completion criteria:**
- All skill groups render dynamically.
- All 24 initial skills display correctly.
- Resume CTA opens `/resume`.
- No duplicated sidebar remains.

## Step 7 — Implement Experience Page

Connect the experience API response.

Implement:

- Introductory section.
- Statistics.
- Timeline.
- Experience cards.
- Technology tags.
- Existing footer.

**Completion criteria:**
- All four initial experience records render.
- Timeline ordering is correct.
- Role, company, period and description are accurate.
- No experience information is separately hardcoded.

## Step 8 — Implement Certifications Page

Connect the certifications API response.

Implement:

- Introductory section.
- Statistics.
- Four functional tabs.
- Certification cards.
- Conditional verification links.
- Empty states.
- Currently Learning section.

**Completion criteria:**
- Each tab filters its own category.
- Empty categories show appropriate empty states.
- Verify links work only when a valid URL exists.
- Learning activities are rendered independently.

## Step 9 — Implement Resume Page

Connect the resume response.

Implement the complete two-page document.

Ensure the same experience and certification records are used by the other Career Matrix pages.

Implement conditional contact information and portrait fallback.

**Completion criteria:**
- Both pages render from the API response.
- Experience bullets fall back to descriptions when necessary.
- Optional fields do not create empty content.
- Resume data remains consistent with the other pages.

## Step 10 — Implement and Verify Print Styles

Add dedicated print CSS.

Test:

- Page dimensions.
- Page breaks.
- Typography.
- Image rendering.
- Content overflow.
- Hidden application navigation.
- White print background.

**Completion criteria:**
- Browser print preview produces exactly two intended resume pages.
- No application sidebar or interactive controls appear in the printed document.
- No important content is clipped or split incorrectly.

## Step 11 — Replace Mock Data with Real API Integration

Once all four pages work against the fixtures, replace mock imports with the real public API calls.

Implement a small reusable fetching layer for:

- Career Matrix.
- Resume.
- Experience.
- Certifications.

Implement consistent:

- Loading states.
- Error states.
- Retry behavior.
- Empty states.

Preserve the existing page components and presentation contracts.

Do not redesign pages when switching from mocks to live data.

**Completion criteria:**
- All four routes consume real service responses.
- Loading and error states work.
- No production content remains hardcoded.
- The mock implementation can be removed without modifying the presentation architecture.

## Step 12 — Implement Administrative CRUD Integration

Connect the existing administrative interface to the Career Matrix management endpoints.

Implement management screens for:

1. Skills.
2. Skill groups.
3. Experience.
4. Certifications and achievements.
5. Learning goals.

Resume-specific content must continue using the existing profile-content management functionality.

Implement create, edit, update, delete and appropriate publication controls.

Ensure all administrative requests enforce authentication and administrator authorization on the backend.

**Completion criteria:**
- All documented CRUD operations work.
- Unauthorized users cannot modify content.
- Administrative changes appear on the appropriate public pages.
- Shared professional information remains consistent across services.

## Step 13 — Final Integration and Verification

Conduct a complete review against the original feature requirements.

Verify:

**Navigation**
- Four routes work.
- Sidebar is consistent.
- No dead links.
- Technology anchor works.

**Career Matrix**
- Dynamic skills.
- Correct group ordering.
- Accurate statistics.
- Resume CTA works.

**Resume**
- Complete two-page layout.
- Shared professional information.
- Optional contact handling.
- Print functionality.

**Experience**
- Correct timeline.
- Complete experience records.
- Accurate periods and tags.
- Shared experience source.

**Certifications**
- Four functional tabs.
- Correct classification.
- Valid verification links.
- Empty states.
- Learning activities.

**Administration**
- CRUD operations.
- Authorization.
- Correct content ownership.
- Public pages reflect administrative changes.

**Responsive and accessibility**
- Desktop, tablet and mobile layouts.
- Keyboard navigation.
- Accessible controls and labels.
- Appropriate focus states.
- No horizontal overflow.

**Completion criteria:**
All documented requirements are implemented, the identified gaps are resolved, and the service behaves consistently with the existing application architecture.

---

# Part H — Explicitly Out of Scope

To prevent unnecessary expansion, the following are not included in this implementation:

1. A standalone Awards page.
2. A standalone Learning Journey page.
3. A standalone CTA page.
4. New `/learning-journey` or `/cta` routes.
5. A separate PDF-generation service or server-rendered PDF endpoint.
6. New resume file-upload functionality.
7. New profile contact fields solely for Career Matrix.
8. A second resume-content management system.
9. Changes to existing Community Record presentation behavior.
10. A redesign of the existing sidebar.
11. Additional navigation categories without an actual page specification.
12. Speculative analytics or engagement features.

These can be considered separately when their requirements are defined.

---

# Part I — Final Dependency Order

The implementation dependency is:

**Foundation**
1. API contracts.
2. Mock fixtures.
3. Shared sidebar and navigation.
4. Shared tone mapping.
5. Shared statistics rendering.

**Frontend implementation**
6. Career Matrix hub.
7. Experience page.
8. Certifications page.
9. Resume page.
10. Print implementation and verification.

**Integration**
11. Real API integration.
12. Administrative CRUD integration.
13. Complete integration and verification.

Steps 6–9 can be developed in parallel after the shared foundations are complete, provided they follow the finalized contracts.

Administrative frontend work can also proceed independently after its contracts and authorization requirements are established, but final integration follows the public presentation and API foundations.

---

# Final Architectural Principle

Career Matrix must remain a focused professional-profile service, not become another general-purpose profile-management system.

Its strength comes from presenting existing professional information through four coordinated experiences:

- Technical expertise.
- Professional resume.
- Career experience.
- Certifications and continuous learning.

The service owns its specialized presentation and management responsibilities while respecting the existing ownership of shared professional information.

**Implementation priority: Correct data ownership → stable API contracts → reusable frontend foundation → individual pages → print support → live integration → administration → verification.**

The objective is a complete, maintainable and independently deployable Career Matrix service that integrates cleanly with the existing application ecosystem without duplicating responsibilities or introducing unnecessary features.