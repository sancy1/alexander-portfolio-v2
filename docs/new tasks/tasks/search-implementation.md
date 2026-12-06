Portfolio Search Sub-App — Backend Research, Architecture & Implementation Roadmap
The objective is to transform the existing static portfolio search page into a complete, production-quality search sub-application, with a properly engineered backend, real-time content indexing, intelligent search, analytics, resilience, and a globally accessible command palette.

This is not simply a matter of replacing an eight-item JavaScript array with an API. Search must become a central discovery service capable of finding information across every relevant section of the portfolio.

I have reviewed both supplied documents:
1. Portfolio Search feature extraction: Documents the existing interface, current implementation, defects, routes, data sources and proposed backend requirements.
2. Portfolio Search backend research and implementation plan: Proposes the database model, API contract, query engine, resilience policies and a 16-sprint roadmap.
The first document establishes what exists and what is broken. The second proposes how to build it. 
1. Executive assessment
(Recommended direction) Build a dedicated Search Service with PostgreSQL-backed indexing, a hybrid full-text and fuzzy search engine, a versioned API, asynchronous indexing where appropriate, and a resilient execution pipeline.

The completed sub-application should support:
- Global search across portfolio content.
- Projects, blog posts, skills, technologies, experience, recommendations and registered pages.
- Full-text search and typo tolerance.
- Relevance ranking and category filtering.
- Faceted search and accurate result counts.
- Pagination and result limits.
- Search suggestions and zero-result recovery.
- Global Ctrl+K / ⌘K command palette.
- Recently viewed pages and recent searches.
- Popular and trending searches.
- Search analytics and content-gap reporting.
- Search index synchronization and reconciliation.
- Caching, rate limiting, observability and graceful degradation.
- Authentication-aware personalization where appropriate.
- Administrative search-index health monitoring.
One important architectural distinction: search indexing, search execution, search analytics and user browsing history are four related but separate responsibilities. Combining them into one table or one endpoint would create unnecessary coupling.
2. Assessment of the existing implementation
The existing application has a useful visual foundation, but its search functionality is largely demonstrative rather than a real site-wide search system.
Existing component	Current limitation	Required transformation
Search index	Eight manually maintained entries	Database-generated index
Search engine	Lowercase substring matching	Full-text and fuzzy matching
Categories	Incomplete category coverage	Complete searchable taxonomy
Result URLs	Manually maintained links	Validated canonical destinations
Global shortcut	Only works on search page	Application-wide command palette
Popular searches	Hardcoded strings	Analytics-backed rankings
Recently viewed	Static links	Actual browsing history
Result ranking	No meaningful relevance score	Weighted ranking
Pagination	Missing	Offset/cursor-based pagination
Analytics	Missing	Event collection and reporting
Suggestions	Missing	Query suggestions and typo recovery
Resilience	No backend protection	Rate limiting, timeouts, circuit breaking
The supplied extraction identifies two broken result destinations, an empty Skills category, and a misleading global keyboard-shortcut instruction. These should be treated as existing defects, not merely future enhancements.
3. Technology research: ApiPilot and Portfolio.Resilience
This section is particularly important because the two libraries should not be treated as ordinary dependencies that are added at the end of development. They should influence the architecture from the beginning.
3.1 ApiPilot — API infrastructure and contract consistency
ApiPilot
(Core infrastructure)

ApiPilot should provide the consistent API infrastructure for the Search Service.

Its responsibilities should include:
Capability	Application in Search
Response envelopes	Standard success and error responses
Error codes	Consistent machine-readable search errors
Request validation	Validate query, filters, limits and pagination
Pagination	Standardized paginated result metadata
Correlation IDs	Trace individual search requests
Exception handling	Convert unexpected exceptions into standard errors
Content negotiation	Consistent request and response media-type handling
Origin and CSRF protection	Protect applicable browser-facing write endpoints
OpenAPI compatibility	Consistent API documentation and contracts
Important research correction: The supplied backend proposal describes ApiPilot primarily as a TypeScript API-testing framework and suggests borrowing its Python envelope conventions. That description is incomplete.

The current ApiPilot ecosystem includes a .NET ApiPilot.Core package, as well as framework-specific adapters and cross-language implementations. This makes it particularly relevant to a .NET backend. The Go implementation also documents the shared wire-contract approach.

The architectural recommendation is to use the actual ApiPilot implementation appropriate to the chosen backend, rather than independently recreating its conventions.
3.2 Portfolio.Resilience — protecting the search execution pipeline
Portfolio.Resilience
(Core infrastructure)

Portfolio.Resilience should protect search operations against excessive load, slow dependencies, temporary failures and cascading failures.

The documented .NET package targets .NET 10 and provides:
Mechanism	Purpose in Search
Retry	Recover from eligible transient failures
Circuit breaker	Stop repeatedly calling an unhealthy dependency
Timeout	Bound operation duration
Rate limiter	Control request frequency
Bulkhead	Limit concurrent work
Hedging	Execute alternative attempts where safe and beneficial
Fallback	Provide a controlled degraded response
Policy composition	Combine resilience mechanisms
Correlation	Connect failures to individual requests
Structured logging	Record resilience events
Latency metrics	Measure execution performance
The ecosystem also lists optional analyzer and OpenTelemetry integrations.

My architectural recommendation: Portfolio.Resilience should protect the boundaries where failures can occur, not indiscriminately wrap every internal method.

For example:
- Protect database search execution against excessive concurrency.
- Protect cache access against dependency failures.
- Protect asynchronous indexing dependencies.
- Apply rate limits to public API endpoints.
- Use bounded timeouts for expensive search operations.
A particularly important distinction: a PostgreSQL query timing out is not automatically a reason to retry it repeatedly. Retries should be limited to classified transient failures, with an overall request time budget.
3.3 How the two libraries work together
Frontend / Global Command Palette

Search page · Ctrl+K · Search suggestions

API Gateway / ASP.NET Core

Authentication · Routing · Request middleware

ApiPilot

Envelopes · Validation · Error codes · Pagination · Correlation
Search Application Service

Query orchestration · Ranking · Filtering · Facets
Portfolio.Resilience

Timeout · Rate limiting · Bulkhead · Circuit breaker · Fallback

PostgreSQL

Search index · Full-text · Trigrams

Cache

Popular searches · Suggestions

The division of responsibility is deliberate:
- ApiPilot standardizes how the application communicates.
- Portfolio.Resilience controls how the application behaves when operations become unreliable.
- The Search Service implements the actual search business logic.
These responsibilities should remain separate.
3.4 Important implementation correction: choose the correct package for the actual backend
There is an important distinction that affects the entire implementation plan.

The current ApiPilot .NET package is divided into three layers:
Package	Responsibility
ApiPilot.Core	Contracts, envelopes, errors, pagination and correlation
ApiPilot.AspNetCore	ASP.NET Core middleware, filters, response handling and OpenAPI
ApiPilot.Security	CSRF, secure cookies, Origin and Fetch Metadata protection
The documented current package versions are ApiPilot 1.0.7 and Portfolio.Resilience 0.9.0, targeting .NET 10.

However, there are also Python implementations:
- apipilot — Python framework-neutral core and ASGI adapter, version 0.1.1.
- portfolio-resilience — Python resilience implementation, version 0.1.0.
This matters because the existing portfolio backend architecture was Django 5 / Django REST Framework, rather than ASP.NET Core.

Recommended implementation decision:

Preserve the existing Django backend if this is the same portfolio system. Use the Python ApiPilot and Portfolio.Resilience implementations, subject to an initial compatibility and conformance test.

Do not introduce a separate .NET microservice simply to consume the .NET NuGet packages. That would add service communication, deployment, authentication and operational complexity without a demonstrated need.

There is one maturity consideration: the Python packages are much newer and have fewer published releases than their .NET counterparts. We must test their actual supported APIs and cross-language contract compatibility before making them foundational dependencies.

If the project is instead deliberately being migrated to .NET 10, use the .NET packages directly.
3.5 What ApiPilot does NOT replace
The original implementation proposal assigns too many responsibilities to ApiPilot.

According to its package documentation, ApiPilot does not provide:
- Search indexing.
- Search ranking.
- Database access.
- Search caching.
- Retry and circuit breaking.
- Authentication and authorization.
- Business-specific search validation.
It standardizes the API boundary and integrates with application-owned mechanisms. Its ASP.NET Core rate-limit integration, for example, uses the framework's rate limiter and supplies standardized rejection responses.

Portfolio.Resilience provides the resilience mechanisms, but it does not replace ApiPilot's response contract.

This separation will guide the implementation.
4. Complete functional scope of the Search Sub-App
Before implementation, we need a clear definition of what the finished application is expected to do.

I recommend dividing its functionality into ten backend capability groups.
4.1 Searchable content management and indexing
(Essential)

The system must know what content exists throughout the portfolio and make that content searchable.
Content type	Information to index
Projects	Name, description, slug, technologies, tags, category
Blog posts	Title, excerpt, body summary, tags, publication date
Skills	Skill name, category, proficiency description
Technologies	Technology name, framework, language, associated projects
Experience	Job title, organization, responsibilities, achievements
Certifications	Certificate name, issuer, description
Recommendations	Author, relationship, recommendation text
Portfolio pages	Page title, description, keywords, canonical URL
Career matrix	Relevant roles, capabilities and associated records
Community records	Publicly accessible records and descriptions
Each source must have an indexing adapter.

For example, when a project is published, its information should automatically become searchable. When its description changes, the index must update. When it is deleted or unpublished, it must disappear from public search.

This must not depend on someone manually editing a search array.

Required indexing operations:
1. Create index document.
2. Update existing document.
3. Remove deleted document.
4. Remove unpublished document.
5. Re-index an individual document.
6. Re-index an entire content category.
7. Rebuild the entire index.
8. Detect missing documents.
9. Detect outdated documents.
10. Recover failed indexing operations.
4.2 Intelligent search engine
(Essential)

A modern search engine should support several matching strategies.
Search mechanism	What it achieves	Example
Exact match	Finds exact titles or terms	VoltSentry
Full-text search	Searches meaningful content	battery health management
Prefix matching	Matches incomplete words	Deplo → Deployment
Phrase matching	Searches word combinations	"AI weather agent"
Fuzzy matching	Handles misspellings	Devlopment → Development
Tag matching	Finds content through keywords	Python, FastAPI
Synonym matching	Understands related terms	AI and artificial intelligence
Multi-field matching	Searches titles, descriptions and tags together	React dashboard
The recommended PostgreSQL implementation is a hybrid of tsvector full-text search and pg_trgm similarity matching.

PostgreSQL supports GIN indexes for full-text search and GIN/GiST trigram indexes for similarity operations. It also documents combining trigram matching with full-text search to identify misspelled terms.

An important distinction: fuzzy matching is not the same as semantic search.

We should implement lexical search first. Embedding-based semantic search can be considered later if actual search analytics demonstrate that conventional matching is insufficient.
4.3 Search ranking and relevance
Results should not be displayed randomly or simply in database insertion order.

The engine should calculate a relevance score using:
- Exact title match.
- Title relevance.
- Phrase match.
- Description relevance.
- Tag and keyword relevance.
- Technology match.
- Category relevance.
- Carefully controlled popularity boost.
- Recency where relevant.
An example weighting model:
Ranking signal	Initial weight
Exact title match	100
Title full-text match	60
Exact tag match	45
Description match	25
Keyword match	15
Popularity boost	0–10
Recency adjustment	0–5
These are starting design weights, not measured values. They must be tuned using a search evaluation dataset.

The engine should also support:
- Stable ordering when scores are equal.
- Category-specific relevance adjustments.
- Exclusion of unpublished content.
- Duplicate-result prevention.
- Optional administrative ranking overrides.
4.4 Category filtering and faceted search
The search application needs a proper category system.

Recommended categories:
1. All.
2. Projects.
3. Blog.
4. Skills.
5. Technologies.
6. Experience.
7. Certifications.
8. Recommendations.
9. Pages.
10. Career Matrix.
11. Community.
Each category should return an accurate result count.

For example, searching for Python might return:
- Projects: 5
- Skills: 3
- Technologies: 2
- Experience: 1
- Blog: 4
Selecting Projects should show only project results.

Important: Facet counts should reflect the current search query but exclude the category's own filter. This prevents the other category counts from incorrectly becoming zero when a category is selected.
4.5 Search suggestions and zero-result recovery
This capability should operate independently of the main result list.

Required functionality:
- Search suggestions while typing.
- Recently searched terms.
- Popular search suggestions.
- Technology suggestions.
- Project-name suggestions.
- Typo correction.
- Suggested alternative queries.
- Related search terms.
- Clear-search action.
- No-result recovery.
Example:

User searches for:

Fast Api deploment

The system should recognize that the user may mean:

FastAPI deployment

It can offer a corrected query rather than silently changing the user's input.

The zero-result recovery sequence should be:
1. Attempt normal full-text search.
2. Attempt fuzzy matching.
3. Generate spelling suggestions.
4. Offer related popular searches.
5. Display relevant categories or content suggestions.
6. Present the AI Portfolio Agent as an alternative discovery mechanism.
The AI Agent should remain a separate feature. Normal search must not require an LLM to function.
4.6 Pagination and result navigation
Required functionality:
- Configurable page size.
- Page number.
- Total results.
- Total pages.
- Previous and next page indicators.
- Stable sorting.
- Optional cursor pagination for larger result sets.
- Filters preserved when navigating pages.
For the initial portfolio, conventional pagination is sufficient. Cursor pagination can be introduced when the size and ordering requirements justify it.
4.7 Global command palette
The command palette is a separate user interaction surface that uses the same search engine.

It should:
- Open from any page using Ctrl+K or ⌘K.
- Close using Escape.
- Search while the user types.
- Display a small number of high-ranking results.
- Support arrow-key navigation.
- Open a selected result using Enter.
- Show recent searches.
- Show popular searches when the query is empty.
- Provide a View All Results action.
- Navigate to /search?q=... when requested.
It should be mounted at the application root, not inside the /search page.
4.8 Recently viewed and recent searches
These must be treated as two different features.
Feature	Meaning	Data source
Recently viewed	Pages the user actually visited	Page-view tracking
Recent searches	Queries the user previously entered	Search history
The distinction matters because someone can visit a project without searching for it.

For anonymous users, local browser storage can provide lightweight history. Authenticated users can have server-side history associated with their authenticated identity.

The backend must derive the identity from the authenticated session, not trust a user_id supplied in a request parameter.
4.9 Search analytics and reporting
The system should measure how effective search actually is.

Required measurements:
- Number of searches.
- Unique search sessions.
- Most frequent queries.
- Popular categories.
- Zero-result searches.
- Result click-through rate.
- Searches that produce no clicks.
- Average number of results.
- Search latency.
- Fuzzy-search usage.
- Search-to-page navigation.
- Most frequently selected results.
These measurements can identify missing content.

For example, if visitors repeatedly search for Go backend projects and receive no results, this may indicate that the portfolio should provide more relevant content or improve its indexing keywords.

Analytics should not indiscriminately store sensitive query text. Introduce retention rules, session pseudonymization and appropriate data minimization.
4.10 Search administration and maintenance
This is missing from the original static interface but is important for a dependable backend.

An administrative search module should provide:
- Search index health.
- Total indexed documents.
- Indexed documents by category.
- Source-to-index synchronization status.
- Last successful reconciliation.
- Failed indexing jobs.
- Re-indexing controls.
- Individual document re-indexing.
- Zero-result query reports.
- Popular query reports.
- Search performance metrics.
- Index rebuild operations.
Only authorized administrators should be able to access these operations.
5. Recommended backend architecture
5.1 Architectural approach
I recommend a modular monolith with independently organized search components, rather than immediately creating a collection of microservices.

The Search Sub-App will have its own domain, service layer, database models, API endpoints, indexing workers and administrative operations.

It can initially operate inside the existing backend while maintaining clear boundaries that would allow extraction into a dedicated service later.
Portfolio Search — Target Architecture
Presentation Layer

Search page · Global command palette · Search filters · Results

API Boundary — ApiPilot

Request validation · Envelopes · Errors · Pagination · Correlation

Search Application Layer

Portfolio.Resilience

Rate limiting · Bulkhead · Timeout · Retry · Circuit breaker · Fallback

PostgreSQL

Search index · Analytics · History · Outbox

Cache / Worker

Cached queries · Indexing jobs · Reconciliation

Content Source Integrations

Projects · Blog · Skills · Experience · Technologies · Recommendations · Pages
5.2 Internal backend modules
The backend should be organized into the following modules.
Module	Responsibility
search	Main search orchestration
indexing	Content extraction and indexing
ranking	Relevance scoring
facets	Category aggregation
suggestions	Suggestions and typo recovery
analytics	Search events and reports
history	Recent searches and viewed pages
command_palette	Backend support for quick search
administration	Index management and reporting
infrastructure	Database, caching and resilience integration
The command palette does not need its own search engine. It should reuse the same query and ranking services with a smaller result limit.
5.3 Database design
The original proposal introduces search_documents and search_events. Those are good starting points, but the complete application needs additional data structures.

I recommend the following schema.

1. search_documents

(Core table)

Stores the searchable representation of each source entity.
- id
- entity_type
- entity_id
- title
- description
- content_text
- category
- type_label
- url_path
- keywords
- tags
- icon_key
- visibility
- published_at
- popularity_score
- search_vector
- source_updated_at
- indexed_at
- created_at
- updated_at
2. search_events

Records actual search activity.
- id
- session_id
- user_id (nullable, server-derived)
- normalized_query
- category_filter
- result_count
- search_duration_ms
- fuzzy_fallback_used
- created_at
3. search_click_events

Tracks which results users select.
- id
- search_event_id
- document_id
- result_position
- created_at
4. recently_viewed

Stores actual page-view history.
- id
- user_id or session_id
- document_id
- viewed_at
5. recent_searches

Stores recent query history for authenticated users where server-side history is enabled.
- id
- user_id
- normalized_query
- last_searched_at
6. search_index_outbox

Reliably communicates source-content changes to indexing workers.
- id
- entity_type
- entity_id
- operation
- payload_version
- created_at
- processed_at
- retry_count
- status
7. search_synonyms

Maintains approved related terms and synonyms.
- id
- term
- synonyms
- category
- is_active
8. search_popular_queries

Optional materialized aggregation for frequently requested queries.
- id
- normalized_query
- search_count
- click_count
- period_start
- period_end
- calculated_at
These are logical tables, not a requirement to create eight separate tables immediately. Some can be introduced in later phases.

Important database improvements:
- Use a unique constraint on (entity_type, entity_id) in search_documents.
- Index category and publication/visibility fields.
- Use GIN for full-text search.
- Use trigram indexes for fuzzy matching.
- Add foreign keys where source records share the same database and lifecycle.
- Use appropriate retention and partitioning strategies for growing event tables.
- Ensure deleting or unpublishing a source record removes its public search representation.
For the search vector, use weighted fields:
- Title: A
- Tags and keywords: B
- Description: C
- Additional content: D
This allows PostgreSQL to distinguish a title match from a match buried in a long description.
5.4 Content indexing and synchronization
This is one of the most important architectural decisions.

There are two approaches:

Approach A: Direct database triggers

When a source record changes, a database trigger updates the search index.

Advantages:
- Immediate synchronization.
- Database-level consistency.
- Relatively simple for a small system.
Disadvantages:
- Business logic becomes coupled to database triggers.
- Complex indexing transformations become harder to maintain.
- Changes to source schemas can affect trigger logic.
Approach B: Transactional outbox with background workers

When a source record changes, its normal database transaction also creates an indexing event in search_index_outbox.

A background worker consumes the event and updates search_documents.

Recommended indexing workflow
1. Source content changes
   A project, blog post or skill is created, updated or unpublished.
2. Outbox event is created
   The event is saved in the same transaction as the source change.
3. Worker retrieves the event
   The indexing worker identifies the affected entity.
4. Indexing adapter extracts content
   It normalizes fields, keywords, category and destination URL.
5. Search document is updated
   The worker performs an idempotent upsert or removal.
6. Event is marked processed
   Failed events are retried according to controlled retry policies.
I recommend the transactional outbox for this architecture because it gives us durable synchronization, controlled retries and the ability to extend indexing without placing complex search logic inside source tables.

A scheduled reconciliation job should still exist. It catches missed events, outdated records and indexing drift.
5.5 Search API design
The API should be versioned from the beginning.

Recommended base path:

/api/v1/search/
Method	Endpoint	Responsibility
GET	/api/v1/search/	Execute search
GET	/api/v1/search/suggestions/	Return search suggestions
GET	/api/v1/search/popular/	Return popular searches
GET	/api/v1/search/recent/	Return recent searches
GET	/api/v1/search/facets/	Return available category counts
POST	/api/v1/search/events/	Record search and interaction events
POST	/api/v1/search/history/view/	Record page views
DELETE	/api/v1/search/history/	Clear user search history
GET	/api/v1/admin/search/health/	Inspect indexing health
POST	/api/v1/admin/search/reindex/	Request index rebuilding
GET	/api/v1/admin/search/analytics/	Administrative analytics
GET	/api/v1/admin/search/zero-results/	Identify unsuccessful searches
Not every endpoint needs to be implemented in the MVP.

Main search request
GET /api/v1/search/?q=python%20backend&category=projects&page=1&page_size=20
Illustrative response using the ApiPilot envelope
{
  "success": true,
  "data": {
    "results": [
      {
        "id": "document-uuid",
        "title": "Backend API Project",
        "description": "A Python backend application.",
        "category": "projects",
        "type_label": "Project",
        "url_path": "/projects/backend-api",
        "icon_key": "code",
        "rank_score": 0.94
      }
    ],
    "facets": {
      "projects": 5,
      "blog": 3,
      "skills": 2,
      "technologies": 4,
      "experience": 1
    },
    "query_interpreted": "python backend",
    "fuzzy_fallback": false,
    "degraded": false
  },
  "pagination": {
    "page": 1,
    "pageSize": 20,
    "totalItems": 15,
    "totalPages": 1,
    "hasNext": false,
    "hasPrevious": false
  },
  "message": null,
  "meta": {
    "requestId": "request-id",
    "timestamp": "2026-12-03T18:00:00Z"
  }
}
This is an illustrative contract, not a claim that these particular search results exist.

The envelope follows ApiPilot's documented success, data, pagination and meta structure. The exact response builder and pagination adapter must be checked against the selected language implementation.

Recommended error codes
Code	HTTP status	Meaning
SEARCH_VALIDATION_ERROR	400	Invalid search parameters
SEARCH_QUERY_TOO_LONG	400	Query exceeds permitted length
SEARCH_INVALID_CATEGORY	400	Unsupported category
SEARCH_RATE_LIMITED	429	Request limit exceeded
SEARCH_UNAVAILABLE	503	Search service temporarily unavailable
SEARCH_INDEXING_FAILED	500	Indexing operation failed
SEARCH_DOCUMENT_NOT_FOUND	404	Requested search document unavailable
These should be registered as application-specific error codes using the ApiPilot error contract, not implemented as an unrelated second response format.
6. Search execution workflow
The search engine should execute a predictable pipeline.

Search request lifecycle
1. Receive the API request and establish correlation ID.
2. Validate query length, category, page size and filters.
3. Normalize whitespace, case and supported query syntax.
4. Check permitted cached results.
5. Execute weighted PostgreSQL full-text search.
6. Apply exact, phrase, prefix and relevance ranking signals.
7. If necessary, execute trigram fuzzy matching.
8. Calculate facet counts and pagination metadata.
9. Map indexed documents to safe public result objects.
10. Record the search event without blocking the main result unnecessarily.
11. Return the standardized ApiPilot response.
Search performance and caching
The following should be considered:
- Cache repeated public search queries.
- Normalize cache keys.
- Include category, page, locale and other relevant filters in cache keys.
- Invalidate or version caches when indexed content changes.
- Cache popular searches.
- Cache suggestions.
- Avoid shared caching of personalized responses.
- Prevent cache stampedes for frequently requested queries.
- Keep cache failure from taking down the search engine.
For a portfolio with hundreds or thousands of indexed documents, PostgreSQL is a reasonable starting point. Elasticsearch or OpenSearch would introduce additional infrastructure that is not presently justified.
6.1 Portfolio.Resilience integration design
The original proposal suggests 60 requests per minute per IP, 50 concurrent requests and a two-second timeout.

These are reasonable initial load-testing hypotheses, not universal production settings.

Recommended policy design:
Operation	Protection
Main search	Rate limit, bulkhead, bounded timeout
Suggestions	Rate limit, caching, bounded timeout
Popular searches	Cache, timeout, circuit protection where appropriate
Indexing worker	Bounded concurrency, transient retry
Database access	Timeout and concurrency protection
Cache access	Timeout and controlled fallback
Reconciliation	Bounded background execution
A few important technical rules:
1. Do not retry validation errors.
2. Do not repeatedly retry expensive queries that have already exceeded their time budget.
3. Use retries for classified transient failures.
4. Do not hedge identical PostgreSQL queries without evidence that doing so improves latency.
5. Use stale cached results where appropriate, with a clear degraded-state indicator.
6. Do not return a fake successful empty result when the search service has actually failed.
Portfolio.Resilience provides policy composition, failure classification and per-call fallback. Its documentation also warns that hedging is unsuitable for non-idempotent operations.

For a multi-instance deployment, the rate limiter must use appropriately shared state; a process-local limiter alone cannot enforce a reliable global per-IP limit.
7. Implementation roadmap — phases, sub-phases and sprints
I recommend six implementation phases, sixteen two-week sprints, with formal completion gates.
Implementation roadmap
6
Phases
16
Two-week sprints
32
Weeks planned
3
Major release checkpoints
The 32-week schedule is a comprehensive delivery plan, not a requirement to delay the first usable release until the end. The backend MVP should be available earlier, followed by incremental frontend and analytics releases.
PHASE 1 — Foundation and infrastructure
(Sprints 1–2)

Objective: Establish the architecture, dependencies, API standards and database foundation before building the actual search engine.
Sub-phase 1.1 — Architecture and technical validation
Sprint 1: Architecture discovery and library integration

Tasks:
1. Inspect the existing portfolio backend and database.
2. Identify actual source models and their relationships.
3. Establish the searchable content taxonomy.
4. Define the Search Service's module boundaries.
5. Create architecture decision records (ADRs).
6. Verify the Python ApiPilot implementation against the actual backend.
7. Verify Portfolio.Resilience Python package functionality.
8. Test middleware and exception compatibility.
9. Define the standardized API envelope.
10. Establish the correlation ID propagation strategy.
11. Define search visibility and publication rules.
12. Establish the testing strategy.
Required deliverables:
- Search architecture document.
- Source-to-search mapping.
- ApiPilot integration proof of concept.
- Portfolio.Resilience integration proof of concept.
- API contract draft.
- Architecture decision records.
Important exit condition: Both libraries must pass integration tests before they are treated as foundational dependencies.
Sub-phase 1.2 — Database and infrastructure foundation
Sprint 2: Database schema and migration

Tasks:
1. Create search_documents.
2. Create search_events.
3. Create search_click_events.
4. Create search_index_outbox.
5. Create recently_viewed.
6. Create recent_searches.
7. Create search_synonyms.
8. Create required foreign keys and constraints.
9. Enable PostgreSQL pg_trgm.
10. Create full-text GIN indexes.
11. Create trigram indexes.
12. Create category indexes.
13. Establish database migration tests.
14. Configure database connection management.
15. Configure cache infrastructure.
16. Establish environment-specific configuration.
Deliverables:
- Database migrations.
- Database entity definitions.
- Indexes and constraints.
- Infrastructure configuration.
- Initial integration tests.
Phase 1 exit: The application has a validated architecture, working library integrations and a functioning database foundation.
PHASE 2 — Data indexing and synchronization
(Sprints 3–5)

Objective: Make every relevant portfolio content source discoverable through the search index.
Sub-phase 2.1 — Source integration
Sprint 3: Projects and blog indexing

Tasks:
1. Implement the project indexing adapter.
2. Implement the blog indexing adapter.
3. Extract titles and descriptions.
4. Extract slugs and canonical URLs.
5. Extract tags and technology keywords.
6. Apply publication and visibility filtering.
7. Implement document creation.
8. Implement document updates.
9. Implement document deletion.
10. Prevent duplicate indexing.
11. Add source-to-index consistency tests.
Deliverable: Published projects and blog posts automatically appear in the search index.
Sub-phase 2.2 — Additional content integration
Sprint 4: Skills, experience and portfolio pages

Tasks:
1. Implement skills indexing.
2. Implement technologies indexing.
3. Implement experience indexing.
4. Implement certification indexing.
5. Implement recommendations indexing.
6. Implement career-matrix indexing.
7. Implement public portfolio-page registry.
8. Implement community-record indexing where applicable.
9. Normalize category names.
10. Validate destination routes.
11. Verify that all required categories return results.
12. Verify that private or unpublished records are excluded.
Deliverable: Complete content-category coverage.
Sub-phase 2.3 — Index synchronization and reliability
Sprint 5: Outbox processing and reconciliation

Tasks:
1. Implement transactional outbox event creation.
2. Implement background indexing workers.
3. Implement event consumption.
4. Implement idempotent indexing operations.
5. Implement failed-event tracking.
6. Implement bounded retries.
7. Implement dead-letter handling for repeatedly failing events.
8. Implement reconciliation jobs.
9. Implement full index rebuilding.
10. Implement individual document re-indexing.
11. Implement category-level re-indexing.
12. Implement indexing health reporting.
13. Test deletion and unpublishing.
14. Test duplicate and out-of-order events.
Deliverable: An automatically maintained search index with recovery and reconciliation mechanisms.

Phase 2 exit: All required content sources are indexed and synchronization can recover from failures.
PHASE 3 — Search engine and API development
(Sprints 6–9)

Objective: Build the actual search intelligence, query processing, API and resilience mechanisms.
Sub-phase 3.1 — Query processing and search execution
Sprint 6: Search query engine

Tasks:
1. Implement query normalization.
2. Implement query validation.
3. Implement tokenization.
4. Implement PostgreSQL full-text search.
5. Implement weighted search vectors.
6. Implement exact-title matching.
7. Implement phrase matching.
8. Implement prefix matching.
9. Implement category filtering.
10. Implement visibility filtering.
11. Implement stable sorting.
12. Implement pagination.
13. Implement result mapping.
Deliverable: A functional search engine returning real portfolio content.
Sub-phase 3.2 — Relevance and intelligent discovery
Sprint 7: Ranking, fuzzy matching and suggestions

Tasks:
1. Implement relevance scoring.
2. Implement title-weighted ranking.
3. Implement tag matching.
4. Implement description matching.
5. Implement pg_trgm fuzzy matching.
6. Implement configurable similarity thresholds.
7. Implement spelling suggestions.
8. Implement synonym expansion.
9. Implement related-query suggestions.
10. Implement zero-result recovery.
11. Implement duplicate-result suppression.
12. Create a relevance evaluation dataset.
13. Tune initial ranking weights.
Deliverable: Intelligent search with typo tolerance and meaningful result ordering.
Sub-phase 3.3 — Facets and complete API
Sprint 8: Faceted search and API contracts

Tasks:
1. Implement category facets.
2. Implement accurate category counts.
3. Implement category-specific filtering.
4. Implement pagination metadata.
5. Implement search suggestions endpoint.
6. Implement popular-search endpoint.
7. Implement recent-search endpoint.
8. Implement search event endpoint.
9. Implement page-view event endpoint.
10. Implement consistent error mapping.
11. Implement ApiPilot response envelopes.
12. Implement OpenAPI documentation.
13. Implement API contract tests.
14. Test invalid filters and pagination boundaries.
Deliverable: Complete documented Search API.
Sub-phase 3.4 — Resilience and backend MVP
Sprint 9: Portfolio.Resilience integration

Tasks:
1. Register resilience policies.
2. Configure public search rate limiting.
3. Configure concurrent request limits.
4. Configure operation timeouts.
5. Configure transient failure classification.
6. Configure retry policies for eligible operations.
7. Configure circuit breakers where appropriate.
8. Implement per-call fallbacks.
9. Implement cached-result degradation.
10. Propagate correlation IDs.
11. Record resilience events.
12. Record latency metrics.
13. Test cache failures.
14. Test database failures.
15. Test circuit opening and recovery.
16. Verify that search remains responsive during dependency degradation.
Deliverable: Production-oriented backend search engine.

Checkpoint 1 — Backend MVP (Sprint 9)

At this stage, the backend should support:
- Real indexed content.
- Full-text and fuzzy search.
- Ranking and facets.
- Pagination.
- Suggestions.
- ApiPilot contracts.
- Portfolio.Resilience protection.
- Index synchronization.
PHASE 4 — Frontend integration and global command palette
(Sprints 10–12)

Objective: Replace the static search implementation and connect the entire experience to the backend.
Sub-phase 4.1 — Search page integration
Sprint 10: Search page API integration

Tasks:
1. Remove the hardcoded eight-item index.
2. Connect the search page to the Search API.
3. Implement debounced requests.
4. Implement loading indicators.
5. Implement result skeletons.
6. Implement error states.
7. Implement category filters.
8. Implement category result counts.
9. Implement pagination.
10. Implement relevance-based result ordering.
11. Map backend icon_key values to frontend icons.
12. Display the correct category badges.
13. Correct broken destination links through canonical route mapping.
14. Implement query parameters in the search URL.
15. Preserve search filters during navigation.
Deliverable: Fully API-driven /search page.
Sub-phase 4.2 — Command palette
Sprint 11: Global keyboard search

Tasks:
1. Create the root-mounted command palette.
2. Implement Ctrl+K.
3. Implement ⌘K.
4. Implement Escape.
5. Implement live search.
6. Implement debouncing.
7. Implement top-five result display.
8. Implement arrow-key navigation.
9. Implement Enter selection.
10. Implement result highlighting.
11. Implement View All Results.
12. Implement loading and error states.
13. Implement accessibility and focus management.
14. Test the palette on every major application route.
Deliverable: Globally accessible portfolio search.
Sub-phase 4.3 — Search experience refinement
Sprint 12: Recent searches and navigation

Tasks:
1. Implement recent-search display.
2. Implement anonymous browser history.
3. Implement authenticated search-history synchronization.
4. Implement recently viewed pages.
5. Implement popular-search suggestions.
6. Implement empty-query suggestions.
7. Implement search clearing.
8. Implement zero-result suggestions.
9. Integrate the AI Agent fallback CTA.
10. Preserve search context where appropriate.
11. Test mobile and desktop layouts.
12. Test keyboard-only navigation.
Deliverable: Complete interactive search experience.

Checkpoint 2 — Search application release

(Sprint 12)

The search interface now uses the real backend, and the global command palette works from anywhere in the application.
PHASE 5 — Analytics and personalization
(Sprints 13–14)

Objective: Make the search application measurable and capable of adapting to actual usage.
Sub-phase 5.1 — Search analytics
Sprint 13: Event collection and measurement

Tasks:
1. Implement search-event collection.
2. Implement result-click tracking.
3. Implement result-position tracking.
4. Implement zero-result reporting.
5. Implement search-session identification.
6. Associate authenticated events with the server-derived user identity.
7. Implement event deduplication.
8. Implement search-history retention.
9. Implement analytics aggregation.
10. Calculate search click-through rates.
11. Calculate zero-result rates.
12. Calculate popular search queries.
Deliverable: Functional search analytics pipeline.
Sub-phase 5.2 — Personalization and administration
Sprint 14: Dynamic search intelligence

Tasks:
1. Replace hardcoded popular searches.
2. Replace hardcoded recently viewed links.
3. Implement rolling popularity calculations.
4. Implement recent-search management.
5. Implement personalized history retrieval.
6. Implement administrative analytics.
7. Implement category usage reporting.
8. Implement content-gap reporting.
9. Implement index health reporting.
10. Implement administrative re-index controls.
11. Implement search performance reporting.
12. Verify analytics privacy and retention rules.
Deliverable: Dynamic search recommendations and administrative visibility.
PHASE 6 — Security, performance and production launch
(Sprints 15–16)

Objective: Validate the entire application under realistic conditions and prepare it for production.
Sub-phase 6.1 — Security and performance
Sprint 15: Production hardening

Tasks:
1. Perform API security review.
2. Verify authentication and authorization.
3. Verify CSRF protection for cookie-authenticated write operations.
4. Verify rate-limit enforcement.
5. Test SQL injection resistance.
6. Validate all query parameters.
7. Verify public/private content isolation.
8. Test administrative access controls.
9. Verify sensitive query data is not unnecessarily logged.
10. Implement appropriate cache expiration.
11. Test concurrent searches.
12. Test database connection exhaustion.
13. Test indexing-worker failures.
14. Perform accessibility testing.
15. Test API error consistency.
16. Perform load testing.
17. Review dependency security and package versions.
Sub-phase 6.2 — Release and deployment
Sprint 16: Production deployment

Tasks:
1. Prepare production migrations.
2. Rebuild the search index.
3. Validate all source categories.
4. Configure production environment variables.
5. Configure background workers.
6. Configure cache infrastructure.
7. Configure resilience policies.
8. Configure application monitoring.
9. Configure error reporting.
10. Configure performance dashboards.
11. Perform end-to-end testing.
12. Verify rollback procedures.
13. Deploy the API.
14. Connect the production frontend.
15. Monitor search performance.
16. Validate production indexing synchronization.
17. Complete technical documentation.
Deliverable: Production-ready Portfolio Search Sub-App.

Checkpoint 3 — Production release (Sprint 16)

All planned search capabilities are deployed, monitored, tested and documented.
8. Sprint dependency matrix
This matrix helps prevent development from proceeding in the wrong order.
Sprint	Main deliverable	Dependency
S1	Architecture and library validation	Existing backend
S2	Database foundation	S1
S3	Projects/blog indexing	S2
S4	Remaining content indexing	S3
S5	Outbox, workers and reconciliation	S3–S4
S6	Core search engine	S5
S7	Ranking and fuzzy search	S6
S8	Facets and API contracts	S6–S7
S9	Resilience and backend MVP	S8
S10	Search page integration	S9
S11	Global command palette	S9–S10
S12	Search history and UX completion	S10–S11
S13	Analytics collection	S8–S12
S14	Popular searches and administration	S13
S15	Security and performance	S9–S14
S16	Deployment and launch	S15
9. Testing strategy and quality assurance
Testing should not be postponed until Phase 6. Every sprint must produce tests for the functionality it introduces.

I recommend seven testing layers.
Testing layer	What must be verified
Unit testing	Query normalization, ranking, filtering, validation
Database integration	Full-text search, trigram search, indexes and transactions
API contract testing	ApiPilot envelopes, errors, pagination and correlation
Indexing testing	Creation, updates, deletion, retries and reconciliation
Resilience testing	Timeouts, circuit breakers, fallbacks and concurrency
End-to-end testing	Search page, command palette and navigation
Load and security testing	Traffic, SQL injection, authorization and rate limits
Important test scenarios
Search correctness
- Search an exact project title.
- Search a partial project title.
- Search using a technology name.
- Search using a misspelled term.
- Search using multiple keywords.
- Search an unpublished project.
- Search for content that has been deleted.
- Search using an unsupported category.
- Search with an empty query.
- Search with an excessively long query.
Index consistency
- Create a project and verify indexing.
- Update a project and verify index replacement.
- Unpublish a project and verify removal from public results.
- Delete a project and verify removal.
- Simulate a failed indexing worker.
- Verify automatic retry and reconciliation.
- Rebuild the complete index and compare document counts.
Resilience
- Simulate database unavailability.
- Simulate cache unavailability.
- Simulate slow database queries.
- Exceed rate limits.
- Exceed concurrency limits.
- Verify circuit-breaker recovery.
- Verify fallback behavior.
- Verify correlation IDs across requests and workers.
Analytics
- Search without clicking a result.
- Search and click a result.
- Search with zero results.
- Verify popular-search aggregation.
- Verify recently viewed pages.
- Verify that anonymous users cannot access another session's history.
Performance acceptance targets
The original proposal specifies a p95 search latency target below 200 ms under 100 concurrent users. This is a useful initial engineering target, provided the database, hosting environment and test dataset are defined.

I recommend the following acceptance criteria:
Metric	Proposed target
Search API p95 latency	Under 200 ms
Command palette search response	Under 300 ms
Concurrent search users	100 in load testing
Index synchronization	Under 60 seconds for normal updates
Indexing failure recovery	Automatically recoverable
Search API availability	99.9% operational target
API contract tests	100% passing
Critical security tests	No unresolved critical findings
These are engineering targets, not established performance measurements. They must be verified under the actual production configuration.
10. Deployment and DevOps requirements
The Search Sub-App needs its own deployment considerations even if it remains part of the existing backend.
Infrastructure components
Component	Responsibility
Backend application	Search API
PostgreSQL	Search documents and metadata
Background worker	Content indexing
Scheduled worker	Reconciliation and analytics aggregation
Cache	Popular queries and repeated searches
Monitoring	API performance and failures
CI/CD	Testing and automated deployment
Environment configuration
The application should have separate configurations for:
- Development.
- Testing.
- Staging.
- Production.
Configuration should cover:
1. Database connection.
2. Cache connection.
3. ApiPilot settings.
4. Portfolio.Resilience policies.
5. Search query limits.
6. Indexing-worker concurrency.
7. Search retention policies.
8. Rate limits.
9. Logging levels.
10. Monitoring and tracing.
Do not hardcode resilience policies, search thresholds or environment-specific settings.
CI/CD pipeline
Recommended workflow:
#chatgpt-mermaid-_r_ni_{font-family:-apple-system-body,ui-sans-serif,-apple-system,system-ui,"Segoe UI",Helvetica,"Apple Color Emoji",Arial,sans-serif,"Segoe UI Emoji","Segoe UI Symbol";font-size:16px;fill:rgb(237, 237, 237);}@keyframes edge-animation-frame{from{stroke-dashoffset:0;}}@keyframes dash{to{stroke-dashoffset:0;}}#chatgpt-mermaid-_r_ni_ .edge-animation-slow{stroke-dasharray:9,5!important;stroke-dashoffset:900;animation:dash 50s linear infinite;stroke-linecap:round;}#chatgpt-mermaid-_r_ni_ .edge-animation-fast{stroke-dasharray:9,5!important;stroke-dashoffset:900;animation:dash 20s linear infinite;stroke-linecap:round;}#chatgpt-mermaid-_r_ni_ .error-icon{fill:rgb(48, 48, 48);}#chatgpt-mermaid-_r_ni_ .error-text{fill:rgb(237, 237, 237);stroke:rgb(237, 237, 237);}#chatgpt-mermaid-_r_ni_ .edge-thickness-normal{stroke-width:1px;}#chatgpt-mermaid-_r_ni_ .edge-thickness-thick{stroke-width:3.5px;}#chatgpt-mermaid-_r_ni_ .edge-pattern-solid{stroke-dasharray:0;}#chatgpt-mermaid-_r_ni_ .edge-thickness-invisible{stroke-width:0;fill:none;}#chatgpt-mermaid-_r_ni_ .edge-pattern-dashed{stroke-dasharray:3;}#chatgpt-mermaid-_r_ni_ .edge-pattern-dotted{stroke-dasharray:2;}#chatgpt-mermaid-_r_ni_ .marker{fill:rgb(175, 175, 175);stroke:rgb(175, 175, 175);}#chatgpt-mermaid-_r_ni_ .marker.cross{stroke:rgb(175, 175, 175);}#chatgpt-mermaid-_r_ni_ svg{font-family:-apple-system-body,ui-sans-serif,-apple-system,system-ui,"Segoe UI",Helvetica,"Apple Color Emoji",Arial,sans-serif,"Segoe UI Emoji","Segoe UI Symbol";font-size:16px;}#chatgpt-mermaid-_r_ni_ p{margin:0;}#chatgpt-mermaid-_r_ni_ .label{font-family:-apple-system-body,ui-sans-serif,-apple-system,system-ui,"Segoe UI",Helvetica,"Apple Color Emoji",Arial,sans-serif,"Segoe UI Emoji","Segoe UI Symbol";color:rgb(237, 237, 237);}#chatgpt-mermaid-_r_ni_ .cluster-label text{fill:rgb(237, 237, 237);}#chatgpt-mermaid-_r_ni_ .cluster-label span{color:rgb(237, 237, 237);}#chatgpt-mermaid-_r_ni_ .cluster-label span p{background-color:transparent;}#chatgpt-mermaid-_r_ni_ .label text,#chatgpt-mermaid-_r_ni_ span{fill:rgb(237, 237, 237);color:rgb(237, 237, 237);}#chatgpt-mermaid-_r_ni_ .node rect,#chatgpt-mermaid-_r_ni_ .node circle,#chatgpt-mermaid-_r_ni_ .node ellipse,#chatgpt-mermaid-_r_ni_ .node polygon,#chatgpt-mermaid-_r_ni_ .node path{fill:rgb(9, 23, 44);stroke:rgb(31, 78, 148);stroke-width:1px;}#chatgpt-mermaid-_r_ni_ .rough-node .label text,#chatgpt-mermaid-_r_ni_ .node .label text,#chatgpt-mermaid-_r_ni_ .image-shape .label,#chatgpt-mermaid-_r_ni_ .icon-shape .label{text-anchor:middle;}#chatgpt-mermaid-_r_ni_ .node .katex path{fill:#000;stroke:#000;stroke-width:1px;}#chatgpt-mermaid-_r_ni_ .rough-node .label,#chatgpt-mermaid-_r_ni_ .node .label,#chatgpt-mermaid-_r_ni_ .image-shape .label,#chatgpt-mermaid-_r_ni_ .icon-shape .label{text-align:center;}#chatgpt-mermaid-_r_ni_ .node.clickable{cursor:pointer;}#chatgpt-mermaid-_r_ni_ .root .anchor path{fill:rgb(175, 175, 175)!important;stroke-width:0;stroke:rgb(175, 175, 175);}#chatgpt-mermaid-_r_ni_ .arrowheadPath{fill:rgb(175, 175, 175);}#chatgpt-mermaid-_r_ni_ .edgePath .path{stroke:rgb(175, 175, 175);stroke-width:1px;}#chatgpt-mermaid-_r_ni_ .flowchart-link{stroke:rgb(175, 175, 175);fill:none;}#chatgpt-mermaid-_r_ni_ .edgeLabel{background-color:rgb(0, 0, 0);text-align:center;}#chatgpt-mermaid-_r_ni_ .edgeLabel p{background-color:rgb(0, 0, 0);}#chatgpt-mermaid-_r_ni_ .edgeLabel rect{opacity:0.5;background-color:rgb(0, 0, 0);fill:rgb(0, 0, 0);}#chatgpt-mermaid-_r_ni_ .labelBkg{background-color:rgba(0, 0, 0, 0.5);}#chatgpt-mermaid-_r_ni_ .cluster rect{fill:rgb(48, 48, 48);stroke:rgba(255, 255, 255, 0.15);stroke-width:1px;}#chatgpt-mermaid-_r_ni_ .cluster text{fill:rgb(237, 237, 237);}#chatgpt-mermaid-_r_ni_ .cluster span{color:rgb(237, 237, 237);}#chatgpt-mermaid-_r_ni_ div.mermaidTooltip{position:absolute;text-align:center;max-width:200px;padding:2px;font-family:-apple-system-body,ui-sans-serif,-apple-system,system-ui,"Segoe UI",Helvetica,"Apple Color Emoji",Arial,sans-serif,"Segoe UI Emoji","Segoe UI Symbol";font-size:12px;background:rgb(48, 48, 48);border:1px solid rgba(255, 255, 255, 0.15);border-radius:2px;pointer-events:none;z-index:100;}#chatgpt-mermaid-_r_ni_ .flowchartTitleText{text-anchor:middle;font-size:18px;fill:rgb(237, 237, 237);}#chatgpt-mermaid-_r_ni_ rect.text{fill:none;stroke-width:0;}#chatgpt-mermaid-_r_ni_ .icon-shape,#chatgpt-mermaid-_r_ni_ .image-shape{background-color:rgb(0, 0, 0);text-align:center;}#chatgpt-mermaid-_r_ni_ .icon-shape p,#chatgpt-mermaid-_r_ni_ .image-shape p{background-color:rgb(0, 0, 0);padding:2px;}#chatgpt-mermaid-_r_ni_ .icon-shape .label rect,#chatgpt-mermaid-_r_ni_ .image-shape .label rect{opacity:0.5;background-color:rgb(0, 0, 0);fill:rgb(0, 0, 0);}#chatgpt-mermaid-_r_ni_ .label-icon{display:inline-block;height:1em;overflow:visible;vertical-align:-0.125em;}#chatgpt-mermaid-_r_ni_ .node .label-icon path{fill:currentColor;stroke:revert;stroke-width:revert;}#chatgpt-mermaid-_r_ni_ .node .neo-node{stroke:rgb(31, 78, 148);}#chatgpt-mermaid-_r_ni_ [data-look="neo"].node rect,#chatgpt-mermaid-_r_ni_ [data-look="neo"].cluster rect,#chatgpt-mermaid-_r_ni_ [data-look="neo"].node polygon{stroke:url(#chatgpt-mermaid-_r_ni_-gradient);filter:drop-shadow( 1px 2px 2px rgba(185,185,185,1));}#chatgpt-mermaid-_r_ni_ [data-look="neo"].swimlane.cluster rect{filter:none;}#chatgpt-mermaid-_r_ni_ [data-look="neo"].node path{stroke:url(#chatgpt-mermaid-_r_ni_-gradient);stroke-width:1px;}#chatgpt-mermaid-_r_ni_ [data-look="neo"].node .outer-path{filter:drop-shadow( 1px 2px 2px rgba(185,185,185,1));}#chatgpt-mermaid-_r_ni_ [data-look="neo"].node .neo-line path{stroke:rgb(31, 78, 148);filter:none;}#chatgpt-mermaid-_r_ni_ [data-look="neo"].node circle{stroke:url(#chatgpt-mermaid-_r_ni_-gradient);filter:drop-shadow( 1px 2px 2px rgba(185,185,185,1));}#chatgpt-mermaid-_r_ni_ [data-look="neo"].node circle .state-start{fill:#000000;}#chatgpt-mermaid-_r_ni_ [data-look="neo"].icon-shape .icon{fill:url(#chatgpt-mermaid-_r_ni_-gradient);filter:drop-shadow( 1px 2px 2px rgba(185,185,185,1));}#chatgpt-mermaid-_r_ni_ [data-look="neo"].icon-shape .icon-neo path{stroke:url(#chatgpt-mermaid-_r_ni_-gradient);filter:drop-shadow( 1px 2px 2px rgba(185,185,185,1));}#chatgpt-mermaid-_r_ni_ .node text{font-size:14px;font-weight:600;letter-spacing:normal;fill:rgb(153, 206, 255);}#chatgpt-mermaid-_r_ni_ .edgeLabels text{font-size:13px;font-weight:600;letter-spacing:-0.08px;fill:rgb(153, 206, 255);}#chatgpt-mermaid-_r_ni_ .node tspan[font-weight="normal"],#chatgpt-mermaid-_r_ni_ .edgeLabels tspan[font-weight="normal"]{font-weight:600;}#chatgpt-mermaid-_r_ni_ .edgeLabel .label rect{opacity:1;rx:13px;ry:13px;fill:rgb(0, 14, 26);stroke:rgb(26, 62, 95);stroke-width:1px;}#chatgpt-mermaid-_r_ni_ .node rect,#chatgpt-mermaid-_r_ni_ .node circle,#chatgpt-mermaid-_r_ni_ .node ellipse,#chatgpt-mermaid-_r_ni_ .node polygon,#chatgpt-mermaid-_r_ni_ .node path{fill:rgb(0, 40, 77);stroke:rgba(255, 255, 255, 0.1);stroke-width:1px;}#chatgpt-mermaid-_r_ni_ .node rect{rx:16px;ry:16px;}#chatgpt-mermaid-_r_ni_ .mermaid-decision .label-container{fill:rgb(0, 14, 26);stroke:rgb(26, 62, 95);stroke-dasharray:2,2;}#chatgpt-mermaid-_r_ni_ .edgePaths .flowchart-link{stroke:rgb(175, 175, 175);stroke-width:1px;stroke-linecap:round;stroke-linejoin:round;}#chatgpt-mermaid-_r_ni_ .marker{fill:rgb(175, 175, 175);stroke:rgb(175, 175, 175);}#chatgpt-mermaid-_r_ni_ :root{--mermaid-font-family:-apple-system-body,ui-sans-serif,-apple-system,system-ui,"Segoe UI",Helvetica,"Apple Color Emoji",Arial,sans-serif,"Segoe UI Emoji","Segoe UI Symbol";}Developer pushes codeGitHub ActionsLint and static analysisUnit testsDatabase integration testsApiPilot contract testsResilience testsBuild applicationDeploy to stagingEnd-to-end testsAll checks pass?Stop deploymentProduction deploymentDatabase migrationsIndex reconciliationHealth verificationProduction monitoringNoYes
One deployment consideration: run database migrations before activating code that depends on the new schema, and coordinate background workers during incompatible schema changes.
11. Important architectural decisions
Before coding, I would formally record the following decisions.
Decision	Recommendation	Reason
Backend architecture	Modular monolith	Avoid unnecessary service complexity
Search database	PostgreSQL	Existing relational data and native search capabilities
Search engine	FTS + pg_trgm	Strong initial lexical search
Search indexing	Transactional outbox	Reliable asynchronous synchronization
Index recovery	Scheduled reconciliation	Detect indexing drift
API standard	ApiPilot	Consistent API contracts
Resilience	Portfolio.Resilience	Controlled failure handling
Cache	Existing cache infrastructure	Avoid introducing unnecessary dependencies
Search analytics	Separate event pipeline	Avoid coupling analytics to search execution
Global search	Root-mounted palette	Works throughout the application
Pagination	ApiPilot-compatible pagination	Consistent API conventions
Semantic search	Future enhancement	Not necessary for initial delivery
Microservices	Defer	No demonstrated need at this scale
One correction to the earlier API example: the documented ApiPilot pagination response uses pageSize. The actual request parameter names should follow the selected ApiPilot adapter's pagination contract rather than introducing a separate page_size convention.
11.1 Additional features deliberately deferred
A complete modern search application does not mean implementing every conceivable search technology immediately.

I would defer:
- Vector embeddings and semantic search.
- AI-generated search summaries.
- Personalized machine-learning ranking.
- External search providers.
- Elasticsearch/OpenSearch migration.
- Complex multilingual stemming.
- Collaborative or social search.
- Advanced search query language.
These are possible future capabilities, not prerequisites for a high-quality portfolio search application.
12. Final definition of done
The Search Sub-App should not be considered complete until the following requirements are satisfied.

Completion checklist (/ complete)

[Reset checklist]
13. Immediate implementation priorities
Although the complete roadmap spans sixteen sprints, I would not start by implementing all the database tables or building the frontend.

The first implementation activities should be:
Order	Immediate activity	Expected output
1	Inspect existing backend and source models	Verified source inventory
2	Verify ApiPilot Python integration	Working API boundary
3	Verify Portfolio.Resilience Python integration	Working resilience proof of concept
4	Define search document model	Approved database design
5	Define indexing event contract	Outbox specification
6	Define Search API contract	Approved endpoint specifications
7	Create database migrations	Search database foundation
8	Index projects and blog posts	First real searchable content
Do not skip the library validation stage. In particular, confirm that the Python ports support the actual operations and middleware integration required by the project, rather than assuming complete parity with their .NET versions.

For reference, the official package documentation is available here:
- ApiPilot — GitHub repository
- ApiPilot.Core — NuGet
- ApiPilot.AspNetCore — NuGet
- Portfolio.Resilience — GitHub repository
- Portfolio.Resilience — NuGet
- PostgreSQL full-text search documentation
- PostgreSQL pg_trgm documentation
14. My final architectural recommendation
The most important thing is to build this as a genuine backend capability rather than an isolated search page.

The Search Sub-App should have three major operational responsibilities:
1. Discovery: Find relevant content quickly and accurately.
2. Intelligence: Understand query intent sufficiently to rank, suggest and recover from unsuccessful searches.
3. Reliability: Maintain a synchronized index, protect dependencies, measure performance and recover from failures.
ApiPilot and Portfolio.Resilience should be foundational parts of this design, with each doing its own job.

I would preserve PostgreSQL as the initial search engine, use a transactional outbox for indexing, maintain a separate analytics pipeline and keep the AI Portfolio Agent independent.

That provides a strong production architecture without overengineering a portfolio application.

The next concrete development milestone should be Sprint 1: verify the actual backend, inspect the source models, validate both Python libraries and produce the technical architecture decisions before writing the search implementation.

Would you like a weekly sprint-review reminder to track this 16-sprint Search Sub-App implementation?

Weekly search sprint review