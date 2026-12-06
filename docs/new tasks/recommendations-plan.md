# Recommendations & Professional Network — Comprehensive Design & Implementation Plan

**Feature:** Recommendations & Professional Network  
**Architecture:** Independent Backend Microservice  
**Access Model:** Public Read-Only, Authenticated Recommendation Submission, Admin-Managed Content  
**Frontend Pages:** 5 primary pages + 1 recommendation submission route  
**Implementation Approach:** API-First, Contract-Driven, Incremental Delivery

---

# Part A — Feature Definition & Architectural Boundaries

## 1. Feature Overview

Recommendations & Professional Network is a social-proof service designed to showcase professional recognition, testimonials, skill endorsements, mentorship relationships, and professional collaborations.

The service consists of five public-facing pages:

1. `/recommendations` — Central hub displaying featured recommendations, all recommendations, and a preview of skill endorsements.
2. `/testimonials` — Long-form testimonials from managers, clients, and collaborators.
3. `/endorsements` — Professional skill endorsement scores and endorsement counts.
4. `/mentors` — Curated professional mentorship relationships.
5. `/peers` — Professional peers and collaborators.

An additional authenticated submission route is required:

6. `/recommendations/new` — Allows signed-in users to submit professional recommendations.

The five public pages share one navigation component and consistent visual styling.

## 1.1 Ownership and Access Rules

**Administrator**

- Full content management permissions over recommendations, testimonials, mentors, and peers.
- Manages endorsement scores and counts.
- Reviews submitted recommendations.
- Approves or rejects pending submissions.
- Controls featured recommendations.
- Manages content ordering and publication status.

**Visitors**

- Read all published content.
- View recommendations and testimonials.
- Explore professional endorsements.
- View mentors and peers.
- Follow available LinkedIn and credential-related external links.

**Authenticated Users**

- Can submit recommendations.
- Can view their own recommendation submission status through the appropriate authenticated endpoint.
- Cannot publish recommendations directly.
- Cannot modify other users' recommendations.
- Cannot modify testimonials, mentors, peers, or curated endorsement scores.

## 1.2 Microservice Responsibilities

The Recommendations & Professional Network service is responsible for:

1. Serving published recommendations.
2. Managing recommendation submissions.
3. Providing recommendation moderation.
4. Presenting long-form testimonials.
5. Managing curated skill endorsements.
6. Presenting mentor profiles.
7. Presenting peer and collaborator profiles.
8. Providing public and administrative API endpoints.
9. Supplying accurate recommendation category counts.
10. Supplying featured content and presentation ordering.

Authentication and user identity must use the existing authentication service.

The service must not introduce a separate authentication mechanism.

## 1.3 Content Ownership Rules

| Content | Ownership | Public visibility |
|---|---|---|
| Recommendations | Admin-managed and user-submitted | Approved only |
| Featured recommendations | Administrator-curated | Approved only |
| Testimonials | Administrator-managed | Published only |
| Endorsements | Administrator-managed | Published values |
| Mentors | Administrator-curated | Published only |
| Peers | Administrator-curated | Published only |

Recommendations submitted by users must remain pending until an administrator approves them.

Testimonials, mentors, and peers are not user-submission features.

---

# Part B — Final Design Decisions

These decisions must be finalized before implementation.

## 2. Shared Navigation and Layout

### 2.1 One Shared RecommendationSideNav

Refactor the existing `src/components/recommendation-nav.tsx` into the single reusable navigation component.

It must be consumed by all five public pages and the new recommendation submission page.

Navigation items:

| Navigation | Destination | Icon |
|---|---|---|
| Recommendations | `/recommendations` | MessageSquareQuote |
| Testimonials | `/testimonials` | MessagesSquare |
| Endorsements | `/endorsements` | BadgeCheck |
| Mentors | `/mentors` | UserRoundCheck |
| Peers | `/peers` | UsersRound |

The active item must receive the existing primary border, background, and glow styling.

### 2.2 Responsive Behavior

Preserve the original responsive design:

- Desktop: vertical sidebar.
- Tablet: responsive navigation layout.
- Mobile: horizontal navigation pills with scrolling where necessary.
- Sidebar width: 220px.
- Full-height desktop navigation with right border.
- Shared active-state behavior across all pages.

Use the existing visual language rather than introducing another navigation design.

### 2.3 Want to Recommend Card

The recommendation CTA must be part of the shared navigation component rather than duplicated across individual pages.

Display it on desktop using `hidden lg:block`.

Content:

**Icon:** Handshake

**Title:** Want to recommend?

**Description:** Know me or worked with me? I'd love your recommendation.

**CTA:** Write a Recommendation →

The existing mailto link must be removed.

### 2.4 Navigation CTA Behavior

The CTA must use the existing authentication session.

- Unauthenticated visitor: redirect to `/login?next=/recommendations/new`.
- Authenticated user: navigate to `/recommendations/new`.
- After successful submission: show confirmation and provide a link back to `/recommendations`.

The authentication guard must also protect the submission route itself. Hiding the CTA or checking authentication only in the frontend is insufficient.

## 3. Recommendation Submission and Moderation

### 3.1 Submission Form

The new route must provide:

- Authenticated user's name.
- Authenticated user's professional role, where available.
- Recommendation category.
- Recommendation text.
- Optional external URL.
- Submit button.

The author identity must come from the authenticated profile.

Users must not be allowed to enter another person's name, role, company, or avatar as their submission identity.

### 3.2 Required Fields

| Field | Requirement |
|---|---|
| Quote | Required |
| Category | Required |
| Optional URL | Optional |
| Author identity | Retrieved from authenticated profile |

Supported categories:

- Work
- Projects
- Mentors

The quote should be a short professional recommendation rather than a long-form testimonial.

### 3.3 Moderation Lifecycle

Every user-submitted recommendation starts with:

`pending`

Supported statuses:

- `pending`
- `approved`
- `rejected`

Lifecycle:

1. User submits recommendation.
2. Backend validates the request and authenticated identity.
3. Backend creates a pending submission.
4. Administrator reviews the submission.
5. Administrator approves or rejects it.
6. Approved recommendations become available in public feeds.
7. Rejected and pending recommendations remain excluded from public feeds.

No automatic publication.

### 3.4 Submission Confirmation

After a successful submission, display:

"Thank you for your recommendation. Your submission is pending review."

Provide a navigation link back to the Recommendations page.

Do not immediately insert the pending submission into the public recommendation list.

## 4. Shared Person Identity

The same individuals appear across recommendations, testimonials, mentors, and peers.

Introduce one shared frontend `Person` contract.

### Person

- `id`
- `name`
- `role`
- `company` (optional)
- `avatar_url` (optional)
- `linkedin_url` (optional)

All relevant records must embed or reference this consistent Person representation.

Create reusable presentation components:

- `PersonAvatar`
- `PersonIdentity`
- `LinkedInLink`

This prevents inconsistent names, portraits, roles, and LinkedIn behavior when the same person appears in multiple sections.

The backend may choose its internal representation, but all public responses must provide a consistent person payload.

## 5. LinkedIn and Avatar Handling

### 5.1 LinkedIn Links

Existing LinkedIn icons are decorative.

Replace them with functional links.

Rules:

- Display the icon only when `linkedin_url` is available.
- Open the actual supplied LinkedIn destination.
- Use an accessible label.
- Open external destinations safely.
- Never render a dead or placeholder link.

### 5.2 Avatars

All profile images must use `person.avatar_url`.

The existing recommendation image assets may remain as initial mock-data fallbacks.

Do not import the same four stock images independently inside individual route files.

Create one reusable avatar component with:

- Configurable sizes.
- Image loading behavior.
- Neutral fallback.
- Consistent circular cropping.

---

# Part C — API Contract Design

## 6. Shared API Types

Create:

`src/types/recommendations.ts`

Include:

- `Person`
- `RecommendationRecord`
- `TestimonialRecord`
- `EndorsementRecord`
- `MentorRecord`
- `PeerRecord`
- `RecommendationStatus`
- `RecommendationCategory`

All page components must consume these shared contracts.

## 7. Public API Endpoints

### 7.1 Recommendations

`GET /recommendations`

Supported query parameters:

- `category` — optional category filter.
- `sort` — `date_desc` or `date_asc`.
- `page` — optional pagination parameter.

Response:

- `items[]` — approved recommendations matching the requested filter.
- `counts`
  - `all`
  - `work`
  - `projects`
  - `mentors`
- `featured[]` — approved recommendations marked as featured.

The category counts must represent the full approved recommendation collection, not just the currently returned page.

Featured recommendations must be administrator-curated using `is_featured`.

Featured items must never bypass approval status.

### 7.2 Testimonials

`GET /testimonials`

Returns published testimonial records.

### 7.3 Endorsements

`GET /endorsements`

Returns all published skill endorsement records.

Sort by endorsement score in descending order.

The hub page uses the top five records from the same endpoint.

The Endorsements page uses the complete returned collection.

### 7.4 Mentors

`GET /mentors`

Returns published mentor records in configured display order.

### 7.5 Peers

`GET /peers`

Returns published peer records in configured display order.

## 8. Authenticated API Endpoints

### 8.1 Submit Recommendation

`POST /recommendations`

Authentication required.

Request:

- `quote`
- `category`
- `optional_url` (optional)

Backend responsibilities:

- Resolve authenticated identity.
- Validate the quote.
- Validate category.
- Validate optional URL.
- Create pending submission.
- Return submission ID and status.

Response:

- `id`
- `status: pending`

### 8.2 Retrieve Own Recommendations

`GET /me/recommendations`

Returns recommendations submitted by the authenticated user, including their current status.

Users must only receive their own submission records.

This endpoint must not expose other users' pending or rejected submissions.

---

# Part D — Administrative API Requirements

## 9. Admin CRUD and Moderation Endpoints

All administrative operations require the existing authentication system and administrator authorization.

### 9.1 Recommendations

`/admin/recommendations`

Supported operations:

- GET
- POST
- PUT
- DELETE

Additional moderation endpoints:

- `POST /admin/recommendations/:id/approve`
- `POST /admin/recommendations/:id/reject`

Responsibilities:

- Retrieve all recommendation records.
- Create administrator-managed recommendations.
- Edit recommendation content.
- Delete recommendations.
- Mark approved recommendations as featured.
- Filter pending submissions.
- Approve submissions.
- Reject submissions.

Approval and rejection must only operate on valid pending records.

### 9.2 Testimonials

`/admin/testimonials`

Supported operations:

- GET
- POST
- PUT
- DELETE

Responsibilities:

- Create testimonials.
- Edit testimonial text.
- Manage author identity.
- Manage ratings.
- Manage publication status.
- Delete testimonials.

Testimonials remain administrator-curated.

### 9.3 Endorsements

`/admin/endorsements/:skill`

Supported operations:

- GET
- PUT

Responsibilities:

- Retrieve a skill endorsement record.
- Update the displayed score.
- Update endorsement count.
- Manage the values presented to visitors.

Endorsements remain curated and read-only for visitors.

No user endorsement submission functionality is included in this implementation.

### 9.4 Mentors

`/admin/mentors`

Supported operations:

- GET
- POST
- PUT
- DELETE

Responsibilities:

- Create mentor records.
- Update mentor information.
- Manage focus areas.
- Manage mentorship dates.
- Edit biography and quotations.
- Manage LinkedIn destinations.
- Configure ordering and publication status.

### 9.5 Peers

`/admin/peers`

Supported operations:

- GET
- POST
- PUT
- DELETE

Responsibilities:

- Create peer records.
- Update collaborator information.
- Manage project collaboration counts.
- Edit quotations.
- Manage LinkedIn destinations.
- Configure ordering and publication status.

---

# Part E — Individual Record Contracts

## 10. RecommendationRecord

- `id`
- `person`
- `quote`
- `category`
- `is_featured`
- `created_at`
- `status` (admin and authenticated-owner contexts only)

Categories:

- `Work`
- `Projects`
- `Mentors`

Public responses contain approved records only.

The status field does not need to be exposed in public responses.

## 11. TestimonialRecord

- `id`
- `person`
- `rating`
- `body`
- `created_at`
- `status` (administrative context)

Rating must be between 1 and 5.

Testimonials contain long-form professional feedback and remain separate from short recommendation records.

## 12. EndorsementRecord

- `id`
- `skill_name`
- `score`
- `endorsement_count`
- `updated_at`

Constraints:

- Score must be between 0 and 100.
- Endorsement count must be a non-negative integer.
- Public ordering must be descending by score.

The score-generation methodology must be documented and approved before presenting the percentages as calculated endorsement strength.

The frontend must display the supplied score and count without independently calculating or modifying either value.

## 13. MentorRecord

- `id`
- `person`
- `mentor_since`
- `focus_area`
- `bio`
- `quote`
- `sort_order`
- `status`

The mentor profile must support:

- Name and professional role.
- Company, where available.
- Portrait.
- LinkedIn destination.
- Mentorship start year.
- Focus area.
- Biography.
- Featured quotation.

## 14. PeerRecord

- `id`
- `person`
- `projects_together`
- `quote`
- `sort_order`
- `status`

The record must support:

- Name.
- Professional role.
- Company, where available.
- Portrait.
- LinkedIn destination.
- Number of projects together.
- Short professional quotation.

---

# Part F — Frontend Design and Component Architecture

## 15. Shared Components

Build the reusable components before implementing individual page content.

### 15.1 Shared Navigation

`src/components/recommendation-nav.tsx`

Responsibilities:

- Five navigation items.
- Active page highlighting.
- Responsive layout.
- Shared recommendation CTA.
- Authentication-aware CTA behavior.

### 15.2 Person Components

Create:

`PersonAvatar`

- Supports 40px, 48px, 56px and 80px variants.
- Reads `avatar_url`.
- Provides neutral fallback.

`PersonIdentity`

- Displays name.
- Displays professional role.
- Displays company when available.

`LinkedInLink`

- Displays only when a valid LinkedIn destination exists.
- Supports accessible labeling.
- Never displays as a decorative, nonfunctional icon.

### 15.3 Content Cards

Build the following reusable components:

- `RecommendationCard`
- `FeaturedRecommendationCard`
- `TestimonialCard`
- `EndorsementCard`
- `MentorCard`
- `PeerCard`

Each card should use the shared Person components wherever applicable.

### 15.4 Shared UI States

Create reusable:

- Loading skeletons.
- Empty states.
- Error states.
- Retry actions.
- Confirmation messages.
- Delete confirmation dialogs.
- Form validation messages.

Do not implement separate loading and error designs for every page.

---

# Part G — Individual Page Implementation

## 16. Recommendations Hub — `/recommendations`

### 16.1 Header

Eyebrow:

PROFESSIONAL NETWORK

Heading:

Recommendations & Endorsements

The word Endorsements retains the existing gradient treatment.

Description:

"Kind words from amazing people I've worked with and learned from."

### 16.2 Featured Recommendations

Display two large featured cards in the right-hand column.

Each card contains:

- 56px portrait.
- Recommendation quotation.
- Author name.
- Professional role.
- LinkedIn link, when available.

Featured records must come from the API's `featured[]` collection.

Only approved and administrator-featured records may appear.

### 16.3 All Recommendations

Section heading:

All Recommendations

Implement four filter pills:

| Filter | Data |
|---|---|
| All | All approved recommendations |
| Work | Work recommendations |
| Projects | Project recommendations |
| Mentors | Mentorship recommendations |

Each pill displays the corresponding count from the API response.

Do not calculate the counts from the currently loaded page.

### 16.4 Sorting

Implement the Most Recent / Oldest First toggle.

Mapping:

- Most Recent → `sort=date_desc`
- Oldest First → `sort=date_asc`

Changing the sort order must trigger a new API request.

Remove the existing reverse-and-concatenate sorting implementation entirely.

### 16.5 Recommendation Cards

Responsive grid:

- Small screens: 1 column.
- Medium screens: 2 columns.
- Large screens: 4 columns where space permits.

Each card contains:

- Circular 40px portrait.
- Name.
- Role and company.
- Recommendation quotation.
- Date.
- LinkedIn link when available.

### 16.6 Endorsements Preview

Display the top five endorsement records.

Use the same endorsement response consumed by `/endorsements`.

Preserve the existing skill-ring visualization.

The preview must not use a separate hardcoded collection.

### 16.7 Recommendation CTA

Use the shared navigation CTA.

Do not introduce another copy inside the main content.

---

## 17. Testimonials — `/testimonials`

### 17.1 Header

Heading:

Client & Team Testimonials

Description:

"Longer, in-depth words from managers, clients, and collaborators who have experienced my work firsthand."

### 17.2 Testimonial Cards

Use a responsive two-column grid.

Each card contains:

- 48px circular portrait.
- Author name.
- Professional role and company.
- Five-star rating row.
- Long-form quotation.
- Publication date.
- LinkedIn link when available.

Ratings must be rendered from the API response.

The number of stars must correspond to the supplied rating.

Testimonials must remain separate from recommendations because they have different content requirements and presentation behavior.

No public testimonial submission form is included.

---

## 18. Endorsements — `/endorsements`

### 18.1 Header

Heading:

Skill Endorsements

Description:

"Skills my colleagues, mentors, and peers have endorsed me for — ranked by endorsement strength."

### 18.2 Endorsement Cards

Use a responsive grid:

- Mobile: 1 column.
- Tablet: 2 columns.
- Desktop: 3–4 columns depending on available width.

Each card contains:

- Skill name.
- Endorsement count with BadgeCheck icon.
- Circular SVG progress ring.
- Percentage value.

### 18.3 Initial Mock Data

The initial fixture must reproduce the ten documented records:

| Skill | Score | Endorsements |
|---|---:|---:|
| Problem Solving | 98% | 42 |
| Full Stack Development | 97% | 38 |
| AI & ML | 96% | 35 |
| Teamwork | 96% | 33 |
| Clean Code | 95% | 31 |
| Communication | 95% | 30 |
| React & TypeScript | 94% | 29 |
| System Design | 93% | 27 |
| Mentorship | 92% | 24 |
| DevOps & CI/CD | 90% | 21 |

These are initial presentation fixtures, not independently verified endorsement measurements.

### 18.4 Interaction Rules

Endorsements are read-only.

Do not add:

- Endorse buttons.
- User rating controls.
- Endorsement submission forms.
- User endorsement history.
- Additional endorsement workflows.

The hub preview and full Endorsements page must share the same API source.

---

## 19. Mentors — `/mentors`

### 19.1 Header

Heading:

My Mentors

Description:

"The people whose guidance shaped how I build, lead, and keep learning."

### 19.2 Mentor Cards

Preserve the original vertically stacked card design.

Each card contains:

- 80px portrait on the left.
- Name.
- Professional role.
- LinkedIn link when available.
- Mentor-since chip.
- Focus-area chip.
- Biography.
- Highlighted quotation.

The mentorship chip uses the GraduationCap icon.

### 19.3 Initial Mock Data

Reproduce the three documented mentor records:

| Name | Role | Since | Focus |
|---|---|---:|---|
| Karan Patel | CTO @ TechFlow | 2021 | Engineering leadership & system design |
| Sarah Johnson | Engineering Manager @ Microsoft | 2022 | Career growth & communication |
| David Kim | AI Engineer @ OpenAI | 2023 | Applied AI & machine learning |

The records must render dynamically.

No user-submission functionality is required for mentors.

---

## 20. Peers — `/peers`

### 20.1 Header

Heading:

Peers & Collaborators

Description:

"Engineers, designers, and product people I've built things with — and who vouch for the work."

### 20.2 Peer Cards

Use a responsive three-column desktop grid.

Each card contains:

- Circular 40px portrait.
- Name.
- Professional role.
- LinkedIn link when available.
- Short quotation.
- Number of projects together.
- UsersRound icon beside the collaboration count.

### 20.3 Initial Mock Data

Reproduce all six documented peer records:

| Name | Role | Projects |
|---|---|---:|
| Rizwan Ahmed | Tech Lead @ Upwork | 6 |
| David Kim | AI Engineer @ OpenAI | 4 |
| Maria García | Product Manager @ Spotify | 3 |
| Sarah Johnson | Engineering Manager @ Microsoft | 5 |
| Arjun Sharma | Senior Software Engineer @ Google | 7 |
| Karan Patel | CTO @ TechFlow | 2 |

The same Person records must be reused when these individuals appear on other pages.

---

# Part H — Recommendation Submission Page

## 21. New Route — `/recommendations/new`

This page is required to replace the existing mailto implementation.

### 21.1 Layout

Use the shared RecommendationSideNav.

Preserve the existing visual theme.

Provide a clear page heading:

Write a Professional Recommendation

Description:

"Share your experience working with me and how our professional relationship has made an impact."

### 21.2 Author Identity

Display the authenticated user's identity as read-only information.

Use the existing profile/session information.

Do not allow identity substitution.

### 21.3 Form Fields

**Recommendation Category**

Select:

- Work
- Projects
- Mentors

**Recommendation Text**

Required textarea for the professional recommendation.

**Optional Link**

Optional external URL.

### 21.4 Submission Behavior

On submission:

1. Validate required fields.
2. Send the request to `POST /recommendations`.
3. Handle the pending response.
4. Display the confirmation message.
5. Provide navigation back to `/recommendations`.

### 21.5 Error Handling

Handle:

- Missing category.
- Empty recommendation.
- Invalid optional URL.
- Expired authentication.
- Network failure.
- Server validation errors.

Do not clear the user's entered text when a recoverable submission error occurs.

---

# Part I — Administrative Interface

## 22. Admin Recommendations Management

Create the administrative route group:

`/admin/recommendations`

Use the existing admin layout and authorization mechanisms.

Provide sub-tabs for:

1. Recommendations.
2. Testimonials.
3. Endorsements.
4. Mentors.
5. Peers.

### 22.1 Recommendations Tab

Provide:

- Recommendations listing.
- Pending filter.
- Approved filter.
- Rejected filter.
- Create recommendation.
- Edit recommendation.
- Delete recommendation.
- Featured toggle.
- Approve action.
- Reject action.

Pending submissions must be visually distinguishable.

Approval and rejection actions must require appropriate confirmation.

### 22.2 Testimonials Tab

Provide:

- Listing.
- Create.
- Edit.
- Delete.
- Rating management.
- Publication management.

Use straightforward form fields and a textarea for testimonial content.

### 22.3 Endorsements Tab

Provide:

- Skill listing.
- Current score.
- Current endorsement count.
- Edit score.
- Edit endorsement count.

Validate the permitted ranges before submission.

### 22.4 Mentors Tab

Provide:

- Listing.
- Create.
- Edit.
- Delete.
- Ordering.
- Publication management.

Form fields must cover the mentor record contract.

### 22.5 Peers Tab

Provide:

- Listing.
- Create.
- Edit.
- Delete.
- Project collaboration count.
- Ordering.
- Publication management.

### 22.6 Admin UI Scope

Keep the administrative interface intentionally simple.

Include:

- Tables or structured listing views.
- Create/edit forms.
- Delete confirmation.
- Basic validation.
- Pending moderation controls.

Do not introduce:

- Bulk editing.
- Rich text editor.
- Media library.
- Advanced analytics.
- Complex moderation workflows.

Portrait management should use the existing image/profile asset workflow rather than introducing another media-management system.

---

# Part J — Step-by-Step Implementation Sequence

The following sequence respects dependencies and prevents frontend work from becoming disconnected from the final API design.

Steps 5–9 can be developed independently after the shared components are completed.

## Step 1 — Finalize API Contracts

Create:

`src/types/recommendations.ts`

Define:

- Person.
- RecommendationRecord.
- TestimonialRecord.
- EndorsementRecord.
- MentorRecord.
- PeerRecord.
- RecommendationStatus.
- RecommendationCategory.

Finalize:

- Public response shapes.
- Authenticated submission contract.
- Admin request and response contracts.
- Sorting parameters.
- Filtering parameters.
- Category count structure.
- Publication behavior.
- Moderation lifecycle.

Document the endorsement score and count contract without inventing an unsupported calculation formula.

**Completion criteria:**

- All types compile.
- Every page has a defined response contract.
- Authenticated and administrative operations have defined request shapes.
- Person is consistent across all relevant records.

## Step 2 — Build Mock Data Fixtures

Create:

`src/lib/mock/recommendations.ts`

Include:

- Two featured recommendations.
- Four all-recommendation records.
- Four testimonials.
- Ten endorsement records.
- Three mentor records.
- Six peer records.
- Authenticated user profile fixture.
- Pending, approved, and rejected recommendation examples.

Use shared Person objects and consistent identities across all content types.

Include LinkedIn URLs on some records and missing URLs on others to test conditional rendering.

Include avatar fallbacks.

Create mock responses for:

- Public endpoints.
- Recommendation submission.
- User submission history.
- Administrative listings.
- Moderation actions.

**Completion criteria:**

- Fixtures match the finalized contracts.
- The same individuals have consistent identity information.
- All five pages can render without independently hardcoded content.
- Submission and moderation states can be tested.

## Step 3 — Refactor Shared Navigation and Authentication Flow

Refactor:

`src/components/recommendation-nav.tsx`

Implement:

- Five navigation items.
- Active route highlighting.
- Responsive navigation.
- Shared recommendation CTA.
- Authenticated and unauthenticated behavior.

Create:

`/recommendations/new`

Implement the route-level authentication guard using the existing authentication context.

Remove the old mailto link completely.

**Completion criteria:**

- All five public pages use the same navigation.
- The submission page uses the same navigation.
- CTA redirects unauthenticated visitors correctly.
- Authenticated visitors reach the submission form.
- No duplicate sidebar or recommendation CTA implementations remain.

## Step 4 — Build Shared Person and Card Primitives

Implement:

- PersonAvatar.
- PersonIdentity.
- LinkedInLink.
- RecommendationCard.
- FeaturedRecommendationCard.
- TestimonialCard.
- EndorsementCard.
- MentorCard.
- PeerCard.

Use the shared Person contract.

Implement avatar fallbacks and conditional LinkedIn rendering.

**Completion criteria:**

- Components render independently from mock data.
- All supported avatar sizes work.
- Missing LinkedIn destinations omit the icon.
- The same Person payload produces consistent identity presentation.

## Step 5 — Implement Recommendations Hub

Connect the hub to mock API responses.

Implement:

- Header.
- Featured recommendations.
- All recommendations.
- Category filters.
- Server-style sorting behavior.
- API-provided category counts.
- Endorsements preview.

Remove the existing buggy sorting implementation.

**Completion criteria:**

- Two featured cards render.
- All four recommendation records render.
- Category filters return the correct records.
- Counts come from the response.
- Sort toggle uses the correct sort parameter.
- Endorsements preview displays the top five records.

## Step 6 — Implement Testimonials Page

Connect the testimonial fixture.

Implement:

- Header.
- Two-column card grid.
- Author identity.
- Star ratings.
- Long-form quotations.
- Dates.
- Conditional LinkedIn links.

**Completion criteria:**

- All four testimonial records render.
- Star ratings match the supplied values.
- Long quotations display correctly.
- Missing LinkedIn destinations do not produce dead icons.

## Step 7 — Implement Endorsements Page

Connect the endorsement fixture.

Implement:

- Header.
- Responsive grid.
- SVG progress rings.
- Skill names.
- Score percentages.
- Endorsement counts.

Ensure the hub preview and full page use the same response source.

**Completion criteria:**

- All ten records render.
- Scores and counts match the API.
- Progress rings represent the supplied score.
- No user endorsement action exists.
- Ordering is correct.

## Step 8 — Implement Mentors Page

Connect mentor fixtures.

Implement:

- Header.
- Stacked mentor cards.
- Portraits.
- Identity.
- Mentorship year chips.
- Focus-area chips.
- Biography.
- Quotation.
- LinkedIn links.

**Completion criteria:**

- All three mentor records render.
- The original card composition is preserved.
- All information is dynamically rendered.

## Step 9 — Implement Peers Page

Connect peer fixtures.

Implement:

- Header.
- Responsive three-column grid.
- Person identity.
- Portrait.
- Quotation.
- LinkedIn links.
- Projects-together count.

**Completion criteria:**

- All six peer records render.
- Project counts match the fixture.
- Shared Person identities remain consistent.

## Step 10 — Implement Recommendation Submission

Complete the new submission route.

Implement:

- Authenticated profile display.
- Category selector.
- Recommendation textarea.
- Optional URL.
- Validation.
- Submit behavior.
- Pending confirmation.
- Error handling.

Connect to the mock submission endpoint first.

**Completion criteria:**

- Authenticated user can submit a valid recommendation.
- Submission receives pending status.
- Unauthenticated user is redirected.
- Identity cannot be changed through the form.
- Errors are displayed correctly.
- Successful submission does not appear in public feeds before approval.

## Step 11 — Implement Administrative Management

Create the admin recommendation management route group.

Implement the five administrative tabs.

Build:

- Listing views.
- Create forms.
- Edit forms.
- Delete confirmations.
- Publication controls.
- Featured recommendation controls.
- Pending moderation queue.
- Approve and reject actions.

Use mock administrative endpoints.

**Completion criteria:**

- All five content types have their documented management functionality.
- Recommendations can be moderated.
- Featured status can be changed.
- Endorsement scores and counts can be edited.
- Unauthorized users cannot access administrative functionality.

## Step 12 — Replace Mock Data with Real API Integration

Once the pages and interactions are working against fixtures, replace mock imports with actual service requests.

Connect:

Public GET requests:

- `/recommendations`
- `/testimonials`
- `/endorsements`
- `/mentors`
- `/peers`

Authenticated requests:

- `POST /recommendations`
- `GET /me/recommendations`

Administrative requests:

- Recommendation CRUD.
- Approval and rejection.
- Testimonial CRUD.
- Endorsement retrieval and updates.
- Mentor CRUD.
- Peer CRUD.

Implement consistent:

- Loading states.
- Error states.
- Retry behavior.
- Form submission feedback.
- Empty states.

Do not redesign the frontend when replacing mock data with live responses.

**Completion criteria:**

- All public pages consume actual API responses.
- Recommendation submission works against the backend.
- Admin management works against the backend.
- Authentication and authorization are respected.
- No production content remains independently hardcoded.

## Step 13 — Final Integration and Verification

Perform a complete feature verification against the original specification.

### Navigation

- Five public pages.
- Shared sidebar.
- Active navigation.
- Responsive layout.
- Working recommendation CTA.

### Recommendations

- Featured records.
- All recommendations.
- Category filtering.
- Accurate counts.
- Correct date sorting.
- Approved-only public visibility.

### Submission

- Authentication guard.
- Profile-derived identity.
- Form validation.
- Pending status.
- Successful confirmation.
- Submission privacy.

### Testimonials

- Correct author information.
- Star ratings.
- Long-form content.
- Functional external links.

### Endorsements

- Ten initial records.
- Correct scores.
- Correct counts.
- Shared hub source.
- Read-only public experience.

### Mentors

- Three initial records.
- Mentor-since information.
- Focus areas.
- Biography.
- Quotations.

### Peers

- Six initial records.
- Project counts.
- Professional identity.
- Quotations.

### Administration

- CRUD operations.
- Recommendation moderation.
- Featured management.
- Publication controls.
- Endorsement updates.
- Authorization.

### Responsive and Accessibility

- Desktop.
- Tablet.
- Mobile.
- Keyboard navigation.
- Accessible form labels.
- Visible focus states.
- Accessible star ratings and progress indicators.
- No horizontal overflow.

**Completion criteria:**

All documented functionality is implemented, all content ownership rules are respected, and the service integrates correctly with the existing application ecosystem.

---

# Part K — Explicitly Out of Scope

To prevent unnecessary feature expansion, the following are excluded:

1. User-submitted testimonials.
2. User-submitted mentor profiles.
3. User-submitted peer profiles.
4. Interactive user skill endorsements.
5. Endorsement voting and rating workflows.
6. Endorsement history and user endorsement management.
7. Verified collaborator badges.
8. Advanced collaborator verification.
9. JSON-LD and additional SEO structured data.
10. Pagination controls on the frontend.
11. Bulk administrative actions.
12. Rich text editing.
13. New media library.
14. Separate authentication system.
15. New standalone pages beyond the five original pages and required recommendation submission page.
16. Changes to navigation components belonging to other services.
17. Advanced analytics and engagement dashboards.

The API may support pagination parameters for future scalability, but pagination controls are not part of this implementation.

---

# Part L — Final Dependency Order

The implementation dependency is:

**Foundation**

1. Finalize API contracts.
2. Build mock fixtures.
3. Refactor shared navigation and authentication flow.
4. Build shared Person and card primitives.

**Frontend pages**

5. Recommendations hub.
6. Testimonials.
7. Endorsements.
8. Mentors.
9. Peers.

Steps 5–9 can be developed in parallel after Step 4.

**Interactions and administration**

10. Recommendation submission.
11. Administrative management and moderation.

**Integration**

12. Replace mock data with real API integration.
13. Final integration and verification.

The submission route depends on the shared navigation and Person components. Administrative recommendation moderation depends on the recommendation management contracts. The remaining administrative tabs can be developed independently once their respective contracts are finalized.

---

# Final Architectural Principle

Recommendations & Professional Network must remain a focused social-proof and professional relationship service.

Its purpose is to communicate professional credibility through five complementary experiences:

- Recommendations demonstrate professional recognition.
- Testimonials provide detailed accounts of professional experiences.
- Endorsements communicate recognized technical and professional strengths.
- Mentors highlight people who have contributed to professional growth.
- Peers demonstrate collaboration and shared project experience.

The service must preserve a clear distinction between user-generated recommendations and administrator-curated content.

**Final implementation priority:**

Correct content ownership → stable API contracts → shared navigation and identity components → individual pages → authenticated submission → administrative moderation → live API integration → complete verification.

The result should be an independently deployable microservice that presents professional credibility consistently, supports genuine community contributions, and integrates cleanly with the existing application ecosystem without duplicating responsibilities or introducing unnecessary functionality.