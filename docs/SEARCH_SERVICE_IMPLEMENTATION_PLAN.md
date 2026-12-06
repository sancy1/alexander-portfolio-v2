# Search Service Implementation Plan

## Overview

This plan implements a dedicated **search-service** microservice following the architectural disciplines established across the Alexander Portfolio platform. The service will provide site-wide search across all portfolio content with **extensibility for future services**.

**Key Principle:** The search service must be designed to automatically discover and index content from any service that joins the platform, without requiring code changes to the search service itself.

## Service Specifications

| Property | Value |
|----------|-------|
| **Service Name** | search-service |
| **Language** | .NET 10 |
| **Port** | 5298 |
| **Database** | Shared PostgreSQL (isolated schema) |
| **Cache** | Redis (shared instance) |
| **Architecture** | Clean Architecture / DDD |
| **API Framework** | ASP.NET Core + ApiPilot |
| **Resilience** | Portfolio.Resilience |
| **Search Engine** | PostgreSQL FTS (tsvector) + pg_trgm |
| **Event Pattern** | Transactional Outbox |
| **Scope** | Backend API only (frontend is separate) |

## Architectural Alignment

### ✅ Disciplines to Follow

1. **Shared Database Architecture** - Own schema/tables in shared PostgreSQL
2. **No Direct Service-to-Service DB** - All communication via REST APIs
3. **Transactional Outbox Pattern** - For indexing events from source services
4. **Notification Service Integration** - Poll outbox for search analytics events
5. **RUN.MD and .env Documentation** - Complete setup documentation
6. **Portfolio.Resilience** - HTTP client resilience patterns
7. **ApiPilot** - API management, correlation, error handling, OpenAPI
8. **Security** - JWT auth, rate limiting, CORS, security headers
9. **Database Migrations** - EF Core migrations
10. **Clean Architecture** - API/Application/Domain/Infrastructure layers
11. **Environment Configuration** - All config via environment variables
12. **Health Checks** - Monitoring endpoints
13. **API Documentation** - OpenAPI/Swagger
14. **Docker** - Containerization
15. **Unique Port** - 5298 (next available)

## Extensibility Design

### Dynamic Service Discovery

The search service will support **automatic discovery of new content sources** through:

1. **Service Registry Pattern**
   - Services register their searchable content types via outbox events
   - Search service maintains a registry of content adapters
   - New services can publish indexing events without search-service code changes

2. **Content Adapter Interface**
   ```csharp
   public interface IContentIndexingAdapter
   {
       string ServiceName { get; }
       string[] SupportedEntityTypes { get; }
       Task<IEnumerable<SearchDocument>> ExtractDocumentsAsync(object sourceData);
       Task<string> GetCanonicalUrlAsync(object sourceData);
   }
   ```

3. **Generic Outbox Consumer**
   - Search service polls all registered services' outbox endpoints
   - Dynamically routes events to appropriate adapters
   - Supports new entity types via configuration

4. **Content Type Registry**
   - Database table `search_content_types` stores registered content types
   - Services can register new types at runtime
   - Search service validates and indexes unknown types gracefully

### Future-Proofing Mechanisms

- **Plugin Architecture**: Content adapters loaded dynamically from configuration
- **Schema Evolution**: search_documents table supports arbitrary entity types
- **Category Flexibility**: Categories not hardcoded - stored in database
- **API Versioning**: `/api/v1/` allows future `/api/v2/` without breaking changes
- **Event-Driven**: New services publish events, search service consumes automatically

## Implementation Phases

### Phase 1: Foundation (Sprints 1-2)

#### Sprint 1: Project Setup & Architecture
- [ ] Create solution structure (SearchService.API, Application, Domain, Infrastructure)
- [ ] Configure .NET 10 project with Clean Architecture
- [ ] Add ApiPilot packages (ApiPilot.AspNetCore, ApiPilot.Security)
- [ ] Add Portfolio.Resilience package
- [ ] Configure Program.cs with middleware pipeline
- [ ] Set up JWT authentication (shared JWT_SECRET)
- [ ] Configure CORS policies
- [ ] Add rate limiting
- [ ] Create base controllers and DTOs
- [ ] Set up logging with correlation IDs
- [ ] Design extensible content adapter interface

#### Sprint 2: Database Foundation
- [ ] Create SearchDbContext (EF Core)
- [ ] Design search_documents table (supports arbitrary entity types)
- [ ] Design search_events table
- [ ] Design search_click_events table
- [ ] Design search_index_outbox table
- [ ] Design recently_viewed table
- [ ] Design recent_searches table
- [ ] Design search_synonyms table
- [ ] Design search_content_types table (for dynamic registration)
- [ ] Enable pg_trgm extension
- [ ] Create GIN indexes for full-text search
- [ ] Create trigram indexes for fuzzy matching
- [ ] Create category indexes
- [ ] Create EF Core migrations
- [ ] Configure database connection with retry
- [ ] Set up Redis connection for caching

### Phase 2: Data Indexing & Synchronization (Sprints 3-5)

#### Sprint 3: Source Service Integration - Projects & Blog
- [ ] Create indexing adapters for project-service
- [ ] Create indexing adapters for blog-service
- [ ] Implement outbox event consumers
- [ ] Create SearchDocument entity
- [ ] Implement document creation/update/delete
- [ ] Extract titles, descriptions, slugs, tags
- [ ] Apply publication/visibility filtering
- [ ] Validate destination routes
- [ ] Add source-to-index consistency tests
- [ ] Register content types in search_content_types

#### Sprint 4: Additional Content Integration
- [ ] Index skills from professional-network-service
- [ ] Index technologies from professional-network-service
- [ ] Index experience from professional-network-service
- [ ] Index certifications from professional-network-service
- [ ] Index recommendations from professional-network-service
- [ ] Index career-matrix data
- [ ] Index pages from landing-page-service
- [ ] Normalize category names
- [ ] Verify all categories return results
- [ ] Register all content types dynamically

#### Sprint 5: Outbox Processing & Reconciliation
- [ ] Implement transactional outbox event creation
- [ ] Implement background indexing workers
- [ ] Implement event consumption with retries
- [ ] Implement dead-letter handling
- [ ] Implement reconciliation jobs
- [ ] Implement full index rebuilding
- [ ] Implement individual document re-indexing
- [ ] Implement category-level re-indexing
- [ ] Create indexing health reporting
- [ ] Test deletion and unpublishing
- [ ] Implement dynamic service registration endpoint

### Phase 3: Search Engine & API (Sprints 6-9)

#### Sprint 6: Core Search Engine
- [ ] Implement query normalization
- [ ] Implement query validation
- [ ] Implement tokenization
- [ ] Implement PostgreSQL full-text search (tsvector)
- [ ] Implement weighted search vectors (title=A, tags=B, desc=C, content=D)
- [ ] Implement exact-title matching
- [ ] Implement phrase matching
- [ ] Implement prefix matching
- [ ] Implement category filtering (dynamic from database)
- [ ] Implement visibility filtering
- [ ] Implement stable sorting
- [ ] Implement pagination

#### Sprint 7: Ranking, Fuzzy Matching & Suggestions
- [ ] Implement relevance scoring
- [ ] Implement title-weighted ranking
- [ ] Implement tag matching
- [ ] Implement description matching
- [ ] Implement pg_trgm fuzzy matching
- [ ] Implement configurable similarity thresholds
- [ ] Implement spelling suggestions
- [ ] Implement synonym expansion
- [ ] Implement related-query suggestions
- [ ] Implement zero-result recovery
- [ ] Create relevance evaluation dataset
- [ ] Tune initial ranking weights

#### Sprint 8: Facets & Complete API
- [ ] Implement category facets with accurate counts (dynamic)
- [ ] Implement category-specific filtering
- [ ] Implement pagination metadata
- [ ] Create SearchController with endpoints:
  - `GET /api/v1/search/` - Main search
  - `GET /api/v1/search/suggestions/` - Suggestions
  - `GET /api/v1/search/popular/` - Popular searches
  - `GET /api/v1/search/recent/` - Recent searches
  - `GET /api/v1/search/facets/` - Category counts
  - `POST /api/v1/search/events/` - Record events
  - `POST /api/v1/search/history/view/` - Record views
  - `DELETE /api/v1/search/history/` - Clear history
- [ ] Create ContentTypeController with endpoints:
  - `GET /api/v1/search/content-types/` - List registered types
  - `POST /api/v1/search/content-types/` - Register new type
  - `DELETE /api/v1/search/content-types/{id}` - Unregister type
- [ ] Implement ApiPilot response envelopes
- [ ] Implement OpenAPI documentation
- [ ] Implement API contract tests
- [ ] Test invalid filters and pagination

#### Sprint 9: Portfolio.Resilience Integration
- [ ] Register resilience policies
- [ ] Configure rate limiting (60 req/min per IP)
- [ ] Configure concurrent request limits (50)
- [ ] Configure operation timeouts (2s)
- [ ] Configure transient failure classification
- [ ] Configure retry policies
- [ ] Configure circuit breakers
- [ ] Implement per-call fallbacks
- [ ] Implement cached-result degradation
- [ ] Propagate correlation IDs
- [ ] Record resilience events
- [ ] Record latency metrics
- [ ] Test cache/database failures
- [ ] Test circuit opening and recovery

### Phase 4: Analytics & Administration (Sprints 10-12)

#### Sprint 10: Search Analytics
- [ ] Implement search-event collection
- [ ] Implement result-click tracking
- [ ] Implement result-position tracking
- [ ] Implement zero-result reporting
- [ ] Implement search-session identification
- [ ] Associate events with server-derived user identity
- [ ] Implement event deduplication
- [ ] Implement search-history retention
- [ ] Implement analytics aggregation
- [ ] Calculate click-through rates
- [ ] Calculate zero-result rates
- [ ] Calculate popular queries

#### Sprint 11: Dynamic Intelligence & Admin
- [ ] Replace hardcoded popular searches
- [ ] Replace hardcoded recently viewed
- [ ] Implement rolling popularity calculations
- [ ] Implement recent-search management
- [ ] Implement personalized history retrieval
- [ ] Create AdminController with endpoints:
  - `GET /api/v1/admin/search/health/` - Index health
  - `POST /api/v1/admin/search/reindex/` - Rebuild index
  - `POST /api/v1/admin/search/reindex/{entity_type}/{entity_id}` - Re-index document
  - `GET /api/v1/admin/search/analytics/` - Analytics
  - `GET /api/v1/admin/search/zero-results/` - Zero-result queries
  - `GET /api/v1/admin/search/content-types/` - Registered types
- [ ] Implement administrative analytics
- [ ] Implement category usage reporting
- [ ] Implement content-gap reporting
- [ ] Verify analytics privacy and retention

#### Sprint 12: Service Integration & Extensibility
- [ ] Implement service registration API
- [ ] Create adapter loading mechanism
- [ ] Implement dynamic content type discovery
- [ ] Test adding new service without code changes
- [ ] Implement service health monitoring
- [ ] Create service integration documentation
- [ ] Test cross-service search scenarios
- [ ] Validate extensibility with mock service

### Phase 5: Security, Performance & Launch (Sprints 13-14)

#### Sprint 13: Production Hardening
- [ ] Perform API security review
- [ ] Verify authentication and authorization
- [ ] Verify CSRF protection
- [ ] Verify rate-limit enforcement
- [ ] Test SQL injection resistance
- [ ] Validate all query parameters
- [ ] Verify public/private content isolation
- [ ] Test administrative access controls
- [ ] Verify sensitive data not logged
- [ ] Implement cache expiration
- [ ] Test concurrent searches
- [ ] Test database connection exhaustion
- [ ] Test indexing-worker failures
- [ ] Test API error consistency
- [ ] Perform load testing (100 concurrent users)
- [ ] Review dependency security

#### Sprint 14: Production Deployment
- [ ] Prepare production migrations
- [ ] Rebuild search index
- [ ] Validate all source categories
- [ ] Configure production environment variables
- [ ] Configure background workers
- [ ] Configure cache infrastructure
- [ ] Configure resilience policies
- [ ] Configure monitoring
- [ ] Configure error reporting
- [ ] Configure performance dashboards
- [ ] Perform end-to-end testing
- [ ] Verify rollback procedures
- [ ] Deploy API
- [ ] Monitor search performance
- [ ] Complete technical documentation
- [ ] Create service onboarding guide for new services

## Database Schema

### search_documents
```sql
CREATE TABLE search_documents (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    entity_type VARCHAR(50) NOT NULL, -- 'project', 'post', 'skill', 'experience', 'page', 'tech', 'recommendation'
    entity_id UUID NOT NULL,
    title VARCHAR(500) NOT NULL,
    description TEXT,
    content_text TEXT,
    category VARCHAR(50) NOT NULL, -- 'projects', 'blog', 'skills', 'technologies', 'experience', 'certifications', 'recommendations', 'pages', 'career_matrix', 'community'
    type_label VARCHAR(50) NOT NULL, -- 'Project', 'Blog', 'Skill', etc.
    url_path VARCHAR(500) NOT NULL,
    keywords TEXT[],
    tags TEXT[],
    icon_key VARCHAR(50),
    visibility VARCHAR(20) DEFAULT 'public', -- 'public', 'private', 'unpublished'
    published_at TIMESTAMP,
    popularity_score DECIMAL(5,2) DEFAULT 0,
    search_vector tsvector,
    source_updated_at TIMESTAMP,
    indexed_at TIMESTAMP DEFAULT NOW(),
    created_at TIMESTAMP DEFAULT NOW(),
    updated_at TIMESTAMP DEFAULT NOW(),
    UNIQUE(entity_type, entity_id)
);

-- Indexes
CREATE INDEX idx_search_documents_category ON search_documents(category);
CREATE INDEX idx_search_documents_visibility ON search_documents(visibility);
CREATE INDEX idx_search_documents_published_at ON search_documents(published_at);
CREATE INDEX idx_search_documents_search_vector ON search_documents USING GIN(search_vector);
CREATE INDEX idx_search_documents_title_trgm ON search_documents USING GIN(title gin_trgm_ops);
CREATE INDEX idx_search_documents_description_trgm ON search_documents USING GIN(description gin_trgm_ops);
```

### search_events
```sql
CREATE TABLE search_events (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    session_id VARCHAR(100),
    user_id UUID, -- nullable, server-derived
    normalized_query VARCHAR(500) NOT NULL,
    category_filter VARCHAR(50),
    result_count INTEGER,
    search_duration_ms INTEGER,
    fuzzy_fallback_used BOOLEAN DEFAULT FALSE,
    created_at TIMESTAMP DEFAULT NOW()
);

CREATE INDEX idx_search_events_query ON search_events(normalized_query);
CREATE INDEX idx_search_events_created_at ON search_events(created_at);
CREATE INDEX idx_search_events_user_id ON search_events(user_id);
```

### search_click_events
```sql
CREATE TABLE search_click_events (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    search_event_id UUID REFERENCES search_events(id) ON DELETE CASCADE,
    document_id UUID REFERENCES search_documents(id) ON DELETE CASCADE,
    result_position INTEGER,
    created_at TIMESTAMP DEFAULT NOW()
);

CREATE INDEX idx_search_click_events_search_event ON search_click_events(search_event_id);
CREATE INDEX idx_search_click_events_document ON search_click_events(document_id);
```

### search_index_outbox
```sql
CREATE TABLE search_index_outbox (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    entity_type VARCHAR(50) NOT NULL,
    entity_id UUID NOT NULL,
    operation VARCHAR(20) NOT NULL, -- 'create', 'update', 'delete'
    payload_version INTEGER DEFAULT 1,
    payload JSONB,
    status VARCHAR(20) DEFAULT 'pending', -- 'pending', 'processing', 'completed', 'failed'
    retry_count INTEGER DEFAULT 0,
    max_retries INTEGER DEFAULT 3,
    last_error TEXT,
    created_at TIMESTAMP DEFAULT NOW(),
    processed_at TIMESTAMP,
    updated_at TIMESTAMP DEFAULT NOW()
);

CREATE INDEX idx_search_index_outbox_status ON search_index_outbox(status);
CREATE INDEX idx_search_index_outbox_entity ON search_index_outbox(entity_type, entity_id);
```

### recently_viewed
```sql
CREATE TABLE recently_viewed (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id UUID, -- nullable for anonymous
    session_id VARCHAR(100),
    document_id UUID REFERENCES search_documents(id) ON DELETE CASCADE,
    viewed_at TIMESTAMP DEFAULT NOW(),
    UNIQUE(user_id, document_id),
    UNIQUE(session_id, document_id)
);

CREATE INDEX idx_recently_viewed_user ON recently_viewed(user_id, viewed_at DESC);
CREATE INDEX idx_recently_viewed_session ON recently_viewed(session_id, viewed_at DESC);
```

### recent_searches
```sql
CREATE TABLE recent_searches (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id UUID NOT NULL,
    normalized_query VARCHAR(500) NOT NULL,
    last_searched_at TIMESTAMP DEFAULT NOW(),
    UNIQUE(user_id, normalized_query)
);

CREATE INDEX idx_recent_searches_user ON recent_searches(user_id, last_searched_at DESC);
```

### search_synonyms
```sql
CREATE TABLE search_synonyms (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    term VARCHAR(200) NOT NULL,
    synonyms TEXT[] NOT NULL,
    category VARCHAR(50),
    is_active BOOLEAN DEFAULT TRUE,
    created_at TIMESTAMP DEFAULT NOW(),
    updated_at TIMESTAMP DEFAULT NOW()
);

CREATE INDEX idx_search_synonyms_term ON search_synonyms(term);
CREATE INDEX idx_search_synonyms_active ON search_synonyms(is_active);
```

### search_content_types
```sql
CREATE TABLE search_content_types (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    service_name VARCHAR(100) NOT NULL,
    entity_type VARCHAR(50) NOT NULL,
    category VARCHAR(50) NOT NULL,
    type_label VARCHAR(50) NOT NULL,
    icon_key VARCHAR(50),
    url_pattern VARCHAR(500), -- e.g., "/projects/{slug}"
    is_active BOOLEAN DEFAULT TRUE,
    registered_at TIMESTAMP DEFAULT NOW(),
    updated_at TIMESTAMP DEFAULT NOW(),
    UNIQUE(service_name, entity_type)
);

CREATE INDEX idx_search_content_types_service ON search_content_types(service_name);
CREATE INDEX idx_search_content_types_active ON search_content_types(is_active);
CREATE INDEX idx_search_content_types_category ON search_content_types(category);
```

## API Endpoints

### Public Endpoints

```
GET /api/v1/search/?q={query}&category={category}&page={page}&page_size={size}
GET /api/v1/search/suggestions/?q={query}
GET /api/v1/search/popular/
GET /api/v1/search/recent/
GET /api/v1/search/facets/?q={query}
POST /api/v1/search/events/
POST /api/v1/search/history/view/
DELETE /api/v1/search/history/
GET /api/v1/search/content-types/
```

### Content Type Management (Requires Service or Admin role)

```
POST /api/v1/search/content-types/
DELETE /api/v1/search/content-types/{id}
PUT /api/v1/search/content-types/{id}
```

### Admin Endpoints (Requires Admin role)

```
GET /api/v1/admin/search/health/
POST /api/v1/admin/search/reindex/
POST /api/v1/admin/search/reindex/{entity_type}/{entity_id}
GET /api/v1/admin/search/analytics/
GET /api/v1/admin/search/zero-results/
GET /api/v1/admin/search/content-types/
```

### Outbox Endpoints (Requires X-Api-Key)

```
GET /api/v1/outbox/pending?consumer={consumer}&limit={limit}
POST /api/v1/outbox/ack
```

## Environment Variables

```bash
# Required
JWT_SECRET=<shared-jwt-secret>
JWT_ISSUER=search-service
JWT_AUDIENCE=portfolio-api
DATABASE_URL=<postgresql-connection-string>
REDIS_URL=<redis-connection-string>
INTER_SERVICE_API_KEY=<inter-service-key>

# Optional
ASPNETCORE_ENVIRONMENT=Development
ASPNETCORE_URLS=http://localhost:5298
CORS_ALLOWED_ORIGINS=http://localhost:3000,http://localhost:5173
EXTERNAL_CORS_ALLOWED_ORIGINS=http://localhost:3000,http://localhost:5173

# Search Configuration
SEARCH_MAX_QUERY_LENGTH=500
SEARCH_DEFAULT_PAGE_SIZE=20
SEARCH_MAX_PAGE_SIZE=100
SEARCH_FUZZY_THRESHOLD=0.3
SEARCH_CACHE_TTL_SECONDS=300

# Rate Limiting
SEARCH_RATE_LIMIT_PER_MINUTE=60
SEARCH_MAX_CONCURRENT_REQUESTS=50
SEARCH_REQUEST_TIMEOUT_MS=2000

# Indexing
INDEXING_WORKER_CONCURRENCY=5
INDEXING_MAX_RETRIES=3
INDEXING_RETRY_DELAY_SECONDS=30
RECONCILIATION_INTERVAL_MINUTES=60
```

## Project Structure

```
services/search-service/
├── SearchService.API/
│   ├── Controllers/
│   │   ├── SearchController.cs
│   │   ├── ContentTypeController.cs
│   │   ├── AdminController.cs
│   │   └── OutboxController.cs
│   ├── DTOs/
│   │   ├── Search/
│   │   ├── ContentType/
│   │   ├── Admin/
│   │   └── Outbox/
│   ├── Middleware/
│   ├── Program.cs
│   ├── appsettings.json
│   └── .env.example
├── SearchService.Application/
│   ├── Interfaces/
│   │   ├── Services/
│   │   ├── Repositories/
│   │   ├── Indexing/
│   │   └── ContentTypes/
│   ├── DTOs/
│   └── Services/
├── SearchService.Domain/
│   ├── Entities/
│   │   ├── SearchDocument.cs
│   │   ├── SearchEvent.cs
│   │   ├── SearchClickEvent.cs
│   │   ├── SearchIndexOutbox.cs
│   │   ├── RecentlyViewed.cs
│   │   ├── RecentSearch.cs
│   │   ├── SearchSynonym.cs
│   │   └── SearchContentType.cs
│   └── Enums/
├── SearchService.Infrastructure/
│   ├── Persistence/
│   │   └── SearchDbContext.cs
│   ├── Repositories/
│   ├── Services/
│   │   ├── SearchService.cs
│   │   ├── IndexingService.cs
│   │   ├── RankingService.cs
│   │   ├── FacetService.cs
│   │   ├── SuggestionService.cs
│   │   ├── AnalyticsService.cs
│   │   └── ContentTypeService.cs
│   ├── Indexing/
│   │   ├── Adapters/
│   │   │   ├── IContentIndexingAdapter.cs
│   │   │   ├── ProjectIndexingAdapter.cs
│   │   │   ├── BlogIndexingAdapter.cs
│   │   │   ├── SkillIndexingAdapter.cs
│   │   │   └── ...
│   │   └── Workers/
│   │       ├── IndexingWorker.cs
│   │       └── ReconciliationWorker.cs
│   ├── Migrations/
│   └── Extensions/
├── SearchService.slnx
├── Dockerfile
├── README.md
└── RUN.MD
```

## Integration Points

### 1. Notification Service
- Add search-service to notification-service polling config
- Search analytics events can trigger notifications (e.g., zero-result alerts)

### 2. Source Services (Producers)
- **Current services**: project-service, blog-service, professional-network-service, landing-page-service
- **Future services**: Any new service can integrate by:
  1. Publishing outbox events with content changes
  2. Registering content types via `POST /api/v1/search/content-types/`
  3. Providing indexing adapter or using generic adapter
- Each service needs to publish indexing events to search-service's outbox
- OR search-service polls their outbox endpoints for content changes

### 3. Frontend (Separate Application)
- Frontend is a **separate application** that serves the entire portfolio
- Will consume Search API endpoints:
  - `GET /api/v1/search/` for search queries
  - `GET /api/v1/search/suggestions/` for autocomplete
  - `GET /api/v1/search/popular/` for trending searches
  - `GET /api/v1/search/recent/` for user history
  - `GET /api/v1/search/facets/` for category counts
  - `POST /api/v1/search/events/` for analytics
- Frontend handles:
  - Search page UI
  - Global command palette (Ctrl+K / ⌘K)
  - Result rendering
  - Category filters
  - Pagination
  - Loading states

### 4. Service Onboarding Guide
New services joining the platform should follow this process:
1. **Register content types**: `POST /api/v1/search/content-types/` with service name, entity types, categories
2. **Publish outbox events**: When content changes, publish events to search-service's outbox
3. **Provide adapter** (optional): For complex content extraction, provide custom indexing adapter
4. **Test integration**: Verify content appears in search results
5. **Monitor**: Track indexing health via admin endpoints

## Testing Strategy

### Unit Tests
- Query normalization
- Ranking algorithm
- Filtering logic
- Validation

### Integration Tests
- Database full-text search
- Trigram fuzzy search
- Indexes and transactions
- API contracts

### Indexing Tests
- Document creation/update/delete
- Retries and reconciliation
- Outbox processing

### Resilience Tests
- Timeouts
- Circuit breakers
- Fallbacks
- Concurrency

### E2E Tests
- Search page
- Command palette
- Navigation

### Load Tests
- 100 concurrent users
- p95 latency < 200ms
- Database connection exhaustion

## Performance Targets

| Metric | Target |
|--------|--------|
| Search API p95 latency | < 200ms |
| Command palette response | < 300ms |
| Concurrent users | 100 |
| Index sync (normal updates) | < 60 seconds |
| Indexing failure recovery | Automatic |
| API availability | 99.9% |

## Security Considerations

- JWT Bearer authentication for user endpoints
- X-Api-Key for inter-service communication
- Admin endpoints require Admin role
- Rate limiting per IP
- SQL injection protection via EF Core
- Input validation on all endpoints
- CORS configuration
- Security headers via middleware
- No sensitive query data in logs
- Session-based user identity (not user_id param)

## Monitoring & Observability

- Structured logging with correlation IDs
- ApiPilot exception middleware
- Portfolio.Resilience metrics
- Search latency tracking
- Index health monitoring
- Zero-result query reporting
- Cache hit/miss ratios
- Database query performance

## Deployment

### Docker
```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 5298

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["SearchService.API/SearchService.API.csproj", "SearchService.API/"]
COPY ["SearchService.Application/SearchService.Application.csproj", "SearchService.Application/"]
COPY ["SearchService.Domain/SearchService.Domain.csproj", "SearchService.Domain/"]
COPY ["SearchService.Infrastructure/SearchService.Infrastructure.csproj", "SearchService.Infrastructure/"]
RUN dotnet restore "SearchService.API/SearchService.API.csproj"
COPY . .
WORKDIR "/src/SearchService.API"
RUN dotnet build "SearchService.API.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "SearchService.API.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "SearchService.API.dll"]
```

### docker-compose addition
```yaml
search-service:
  build:
    context: ./services/search-service
    dockerfile: Dockerfile
  ports:
    - "5298:5298"
  environment:
    - ASPNETCORE_ENVIRONMENT=Development
    - DATABASE_URL=${DATABASE_URL}
    - REDIS_URL=${REDIS_URL}
    - JWT_SECRET=${JWT_SECRET}
    - INTER_SERVICE_API_KEY=${INTER_SERVICE_API_KEY}
  depends_on:
    - postgres
    - redis
```

## Success Criteria

### Core Search Functionality
- [ ] All content sources indexed and searchable
- [ ] Full-text and fuzzy search working
- [ ] Relevance ranking implemented
- [ ] Category facets with accurate counts
- [ ] Pagination working
- [ ] Suggestions and typo recovery
- [ ] Search analytics collecting data
- [ ] Admin dashboard for index health

### Extensibility
- [ ] New services can register content types without code changes
- [ ] Dynamic content type discovery working
- [ ] Generic outbox consumer handles unknown entity types
- [ ] Service onboarding guide complete
- [ ] Mock service successfully integrated for testing

### Technical Requirements
- [ ] Portfolio.Resilience protecting all operations
- [ ] ApiPilot contracts consistent
- [ ] p95 latency < 200ms
- [ ] 99.9% availability
- [ ] All tests passing
- [ ] Documentation complete
- [ ] RUN.MD and .env.example created

### Integration
- [ ] Notification service polling configured
- [ ] All current services integrated
- [ ] Outbox pattern implemented
- [ ] Health checks working
- [ ] Docker containerization complete

## Next Steps

1. **Sprint 1**: Create project structure and validate ApiPilot/Portfolio.Resilience integration
2. **Sprint 2**: Implement database schema and migrations (including search_content_types)
3. **Sprint 3**: Build indexing adapters for projects and blog
4. **Sprint 12**: Implement service registration and extensibility mechanisms
5. **Continue through all 14 sprints**

## Notes

- This is a **dedicated microservice**, not a modular monolith, to maintain consistency with the platform architecture
- Uses **.NET 10** to leverage ApiPilot.AspNetCore and Portfolio.Resilience NuGet packages
- **Port 5298** is the next available port in the sequence
- **Backend-only** - Frontend is a separate application that will consume this API
- **Extensible by design** - New services can integrate without code changes to search-service
- Will need to be added to notification-service polling configuration
- Source services will need to publish indexing events OR search-service will poll their outbox endpoints
- Dynamic content type registration allows runtime discovery of new content sources
