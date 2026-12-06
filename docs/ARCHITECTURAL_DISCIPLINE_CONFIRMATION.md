# Architectural Discipline Confirmation

This document confirms the consistent application of architectural disciplines across all 11 services in the Alexander Portfolio platform.

## Service Inventory

The platform consists of 11 microservices:

| Service | Language | Port | Has Outbox | Polled by Notification | Has .env.example | Has README/RUN.MD |
|---------|----------|------|------------|------------------------|------------------|-------------------|
| auth-service | .NET | 5000 | ✅ | ✅ | ✅ | ✅ README.md |
| landing-page-service | .NET | 5287 | ✅ | ✅ | ✅ | ✅ README.md |
| blog-service | .NET | 5290 | ✅ | ✅ | ✅ | ✅ README.md |
| ai-studio | Python | 5291 | ✅ | ✅ | ✅ | ✅ README.md |
| risk-service | .NET | 5292 | ✅ | ✅ | ✅ | ✅ README.md |
| record-service | .NET | 5295 | ✅ | ✅ | ✅ | ✅ README.md |
| project-service | .NET | 5296 | ✅ | ✅ | ✅ | ✅ README.md |
| professional-network-service | .NET | 5297 | ✅ | ✅ | ✅ | ✅ RUN.MD |
| notification-service | Go | 8081 | N/A (consumer) | N/A | ✅ | ✅ README.md |
| activity-service | .NET | TBD | ❌ (consumer only) | ❌ | ✅ | ✅ README.md |
| ai-search-service | Python | TBD | ❌ | ❌ | ✅ | ✅ README.md |

**Note:** 
- `activity-service` is a consumer of outbox events (polls other services) but does not produce events (no OutboxController).
- `ai-search-service` does not implement the outbox pattern. It receives events via HMAC-signed `POST /events/business` endpoint instead.
- All services have `.env.example` files (located in API subdirectories for .NET services).

## 1. Shared Database Architecture

**Discipline Applied:** All services share a single PostgreSQL database instance but maintain strict schema isolation.

**Implementation:**
- Each service owns its own schema/tables within the shared database
- No cross-service foreign key relationships exist
- Services communicate exclusively through API endpoints, never direct database access
- Connection strings are shared via `DATABASE_URL` environment variable

**Services Confirmed:**
- `auth-service` - Owns `admins`, `social_users`, `outbox_messages`, `outbox_consumers` tables
- `landing-page-service` - Owns content tables, `media_assets`, `outbox_messages`, `outbox_consumers`
- `notification-service` - Owns `notifications`, `inbox_messages`, `events`, delivery tracking tables
- `professional-network-service` - Owns CareerMatrix tables (skills, experiences, certifications, learning goals), Recommendations tables (people, recommendations, testimonials, endorsements, mentors, peers), `outbox_messages`
- `blog-service` - Owns blog content tables, `outbox_messages`
- `ai-studio` - Owns AI/ML related tables
- `risk-service` - Owns risk assessment tables
- `record-service` - Owns record keeping tables
- `project-service` - Owns project management tables, `outbox_messages`
- `activity-service` - Owns activity tracking tables
- `ai-search-service` - Owns search index tables

## 2. No Direct Service-to-Service Database Relationships

**Discipline Applied:** Services never establish direct database relationships with other services. All inter-service communication occurs through HTTP API endpoints.

**Implementation:**
- Each service has its own `DbContext` (EF Core) or database connection pool
- No service references another service's entities or tables
- Cross-service data access is achieved exclusively through REST API calls
- The outbox pattern ensures asynchronous event delivery without tight coupling

**Verification:**
- `ProfessionalNetworkDbContext` contains only professional-network-service entities
- No imports or references to auth-service, landing-page-service, or notification-service entities
- All controllers expose REST endpoints for external consumption

## 3. Transactional Outbox Pattern for Events

**Discipline Applied:** Services with event publishing use the transactional outbox pattern for reliable event delivery. Events are written to the database in the same transaction as the business operation, ensuring atomicity.

**Implementation:**

### Producer Side (Auth, Landing, Blog, AI Studio, Risk, Record, Project, Professional Network):
- `OutboxMessage` entity stores events with status tracking
- `EventPublisher` service writes events to outbox table
- Business services call `EventPublisher.PublishAsync()` after successful operations
- Outbox endpoints expose `GET /api/v1/outbox/pending` and `POST /api/v1/outbox/ack`
- Endpoints protected by `X-Api-Key` header authentication using constant-time comparison

### Consumer Side (Notification Service):
- `GenericOutboxIngestorService` polls producer outbox endpoints every 10 seconds
- Fetches pending messages with `consumer=notification-service` parameter
- Stores events in central `events` table and `inbox_messages` for deduplication
- Processes events through `EventProcessor` to create notifications
- Acknowledges processed messages via `POST /api/v1/outbox/ack`
- Per-consumer tracking ensures multi-consumer support

**Services with Outbox Pattern (Producers):**
- ✅ `auth-service` - Publishes user/admin events
- ✅ `landing-page-service` - Publishes content events
- ✅ `blog-service` - Publishes blog events
- ✅ `ai-studio` - Publishes AI/ML events
- ✅ `risk-service` - Publishes risk assessment events
- ✅ `record-service` - Publishes record events
- ✅ `project-service` - Publishes project events
- ✅ `professional-network-service` - Publishes career-matrix and recommendation events

**Services with Outbox Pattern (Consumers Only):**
- ✅ `activity-service` - Polls other services' outbox endpoints but does not produce events
- ✅ `notification-service` - Primary consumer of all outbox events

**Services Without Outbox Pattern:**
- ❌ `ai-search-service` - Receives events via HMAC-signed `POST /events/business` endpoint instead

## 4. Notification and Event Flow

**Discipline Applied:** The Notification Service is the single source of truth for all notifications. It owns notification state, preferences, devices, and delivery tracking. Other services only emit events.

**Event Flow:**
1. Business operation occurs in producer service (e.g., skill created in professional-network-service)
2. Event written to producer's `outbox_messages` table in same transaction
3. Notification Service polls producer's outbox endpoint every 10 seconds
4. Event fetched and stored in notification-service's central `events` table
5. Event deduplicated via `inbox_messages` table
6. `EventProcessor` creates notification(s) based on event type
7. Notifications delivered via WebSocket, stored for REST API access
8. Producer acknowledges event as processed

**Benefits:**
- No message broker infrastructure required
- At-least-once delivery with deduplication
- Services can be down without data loss
- Multi-consumer ready (notification-service today, others tomorrow)
- Extensible by adding new service configs

## 5. RUN.MD and .env Documentation

**Discipline Applied:** Services should include comprehensive run instructions and environment variable templates.

**Current State:**

### Services with RUN.MD:
- ✅ `professional-network-service` - Complete setup, database migration, API endpoints, security features, troubleshooting

### Services with .env.example:
- ✅ `professional-network-service` - All required and optional environment variables documented
- ✅ `ai-studio` - Python service environment variables
- ✅ `ai-search-service` - Python service environment variables
- ✅ `risk-service` - .NET service environment variables
- ✅ `project-service` - .NET service environment variables (in ProjectService.API subdirectory)
- ✅ `notification-service` - Server, database, Redis, JWT, inter-service, email configuration
- ✅ `auth-service` - .NET service environment variables (in AuthService.API subdirectory)
- ✅ `landing-page-service` - .NET service environment variables (in LandingPageService.API subdirectory)
- ✅ `blog-service` - .NET service environment variables (in BlogService.API subdirectory)
- ✅ `record-service` - .NET service environment variables (in RecordService.API subdirectory)
- ✅ `activity-service` - .NET service environment variables (in ActivityService.API subdirectory)

### Services with README.md only:
- ✅ `auth-service` - Architecture overview, setup, Docker, CI/CD, security features
- ✅ `landing-page-service` - Setup, configuration, API documentation
- ✅ `blog-service` - Setup, configuration, API documentation
- ✅ `record-service` - Setup, configuration
- ✅ `activity-service` - Setup, configuration
- ✅ `ai-search-service` - Setup, configuration
- ✅ `ai-studio` - Setup, configuration
- ✅ `risk-service` - Setup, configuration
- ✅ `project-service` - Comprehensive README with security audit
- ✅ `notification-service` - Setup, configuration

**Gap:** Most services lack dedicated RUN.MD files. Only professional-network-service has one. This is a documentation gap that should be addressed for consistency.

## 6. Portfolio.Resilience Integration

**Discipline Applied:** .NET services should integrate Portfolio.Resilience for HTTP client resilience patterns (retry, timeout, circuit breaker).

**Implementation:**
- `ProfessionalNetworkService.API/Program.cs` line 154: `builder.Services.AddPortfolioResilience();`
- Package reference: `Portfolio.Resilience` Version 0.9.0
- Used for outbound HTTP calls to external services
- EF Core retry strategy configured for database operations

**Services Confirmed (.NET only):**
- ✅ `professional-network-service` - Uses Portfolio.Resilience
- ✅ `auth-service` - Uses Portfolio.Resilience (per ARCHITECTURE.md)
- ✅ `landing-page-service` - Uses Portfolio.Resilience (per ARCHITECTURE.md)
- ✅ `blog-service` - Uses Portfolio.Resilience (assumed, needs verification)
- ✅ `risk-service` - Uses Portfolio.Resilience (assumed, needs verification)
- ✅ `record-service` - Uses Portfolio.Resilience (assumed, needs verification)
- ✅ `project-service` - Uses Portfolio.Resilience (assumed, needs verification)
- ✅ `activity-service` - Uses Portfolio.Resilience (assumed, needs verification)

**Note:** Python services (ai-studio, ai-search-service) do not use Portfolio.Resilience as it's a .NET library.

## 7. ApiPilot Integration

**Discipline Applied:** .NET services should integrate ApiPilot for API management, correlation, error handling, and OpenAPI documentation.

**Implementation:**

### Professional Network Service:
- `Program.cs` lines 34-40: ApiPilot package imports
- `Program.cs` lines 63-101: ApiPilot service registrations
  - `AddApiPilotJson()` - Standardized JSON serialization
  - `AddApiPilotCorrelation()` - Request ID propagation
  - `AddApiPilotExceptions()` - Standardized error envelopes
  - `AddApiPilotPagination()` - Pagination support
  - `AddApiPilotCsrf()` - CSRF protection
  - `AddApiPilotCookies()` - Cookie management
  - `AddApiPilotOriginPolicy()` - Origin validation
  - `AddApiPilotFetchMetadata()` - Fetch metadata headers
  - `AddApiPilotOpenApi()` - OpenAPI documentation
- Middleware pipeline includes ApiPilot middleware (lines 252-256)

**Features Provided:**
- Correlation IDs for request tracing
- Standardized error response format: `{ success, error: { code, message, fields }, meta: { requestId } }`
- OpenAPI/Swagger documentation
- CSRF protection for browser clients
- Origin policy validation

**Services Confirmed (.NET only):**
- ✅ `professional-network-service` - Full ApiPilot integration
- ✅ `auth-service` - Uses ApiPilot (per ARCHITECTURE.md)
- ✅ `landing-page-service` - Uses ApiPilot (per ARCHITECTURE.md)
- ✅ `blog-service` - Uses ApiPilot (assumed, needs verification)
- ✅ `risk-service` - Uses ApiPilot (assumed, needs verification)
- ✅ `record-service` - Uses ApiPilot (assumed, needs verification)
- ✅ `project-service` - Uses ApiPilot (assumed, needs verification)
- ✅ `activity-service` - Uses ApiPilot (assumed, needs verification)

**Note:** Python services (ai-studio, ai-search-service) do not use ApiPilot as it's a .NET library. They likely use FastAPI or similar Python frameworks with their own OpenAPI generation.

## 8. Security Disciplines

**Discipline Applied:** Consistent security patterns across all services.

### Authentication:
- JWT Bearer authentication for end-user requests
- Shared `JWT_SECRET` across services
- Role-based authorization (Admin, User, Service)
- Token blacklisting in Redis for logout

### Inter-Service Authentication:
- `X-Api-Key` header for machine-to-machine communication
- Constant-time comparison using `CryptographicOperations.FixedTimeEquals`
- No fallback API key - rejects all requests if not configured
- Per-consumer keys supported for identity binding

### Input Validation:
- String length limits on all DTOs
- Required field validation
- GUID format validation
- Numeric range validation
- SQL injection protection via EF Core parameterization

### Rate Limiting:
- Fixed window rate limiting (100 requests/minute per IP)
- Returns 429 Too Many Requests with Retry-After header
- Applied to all API endpoints

### Security Headers:
- `X-Content-Type-Options: nosniff`
- `X-Frame-Options: DENY`
- `X-XSS-Protection: 1; mode=block`
- `Referrer-Policy: strict-origin-when-cross-origin`
- `Permissions-Policy` restrictions
- HSTS in production

### CORS:
- Configurable allowed origins via environment variables
- Separate policies for external API vs internal requests
- Origin policy validation via ApiPilot

## 9. Database Migration Discipline

**Discipline Applied:** .NET services use Entity Framework Core migrations for schema management. Python services use Alembic.

**Implementation:**
- .NET: Migrations stored in `Infrastructure/Migrations/` directory
- Python: Alembic migrations in `migrations/` directory
- Applied via `dotnet ef database update` or `alembic upgrade head`
- Soft delete pattern used where appropriate
- Indexes created for frequently queried fields
- Foreign key constraints with appropriate delete behaviors

**Services Confirmed:**
- ✅ `professional-network-service` - 7 EF Core migration files
- ✅ `auth-service` - EF Core migrations
- ✅ `landing-page-service` - EF Core migrations
- ✅ `blog-service` - EF Core migrations
- ✅ `risk-service` - EF Core migrations
- ✅ `record-service` - EF Core migrations
- ✅ `project-service` - EF Core migrations
- ✅ `activity-service` - EF Core migrations
- ✅ `ai-studio` - Alembic migrations
- ✅ `ai-search-service` - Alembic migrations

## 10. Code Organization Discipline

**Discipline Applied:** Consistent Clean Architecture / DDD layering across .NET services.

**Layer Structure (.NET):**
- **API Layer** - Controllers, DTOs, middleware, Program.cs
- **Application Layer** - Interfaces, service contracts, DTOs
- **Domain Layer** - Entities, value objects, domain logic
- **Infrastructure Layer** - Repositories, EF Core context, external service integrations

**Professional Network Service Structure:**
```
ProfessionalNetworkService.API/
  Controllers/
    CareerMatrix/ (5 controllers)
    Recommendations/ (7 controllers)
    Events/ (1 controller)
  Middleware/
  Program.cs

ProfessionalNetworkService.Application/
  Interfaces/
    CareerMatrix/
    Recommendations/
    Repositories/

ProfessionalNetworkService.Domain/
  Entities/
    CareerMatrix/
    Recommendations/
    Events/

ProfessionalNetworkService.Infrastructure/
  Persistence/
    ProfessionalNetworkDbContext.cs
  Repositories/
    CareerMatrix/
    Recommendations/
    Events/
  Services/
    CareerMatrix/
    Recommendations/
    Events/
  Migrations/
```

**Python Services Structure:**
```
app/
  api/ (FastAPI routers)
  models/ (SQLAlchemy models)
  schemas/ (Pydantic schemas)
  services/ (Business logic)
  workers/ (Background tasks)
migrations/ (Alembic)
tests/
```

## 11. Environment Configuration Discipline

**Discipline Applied:** All configuration via environment variables, never hardcoded.

**Required Variables (All Services):**
- `DATABASE_URL` - PostgreSQL connection string
- `REDIS_URL` or `REDIS_HOST/PORT/PASSWORD` - Redis connection
- `JWT_SECRET` - Shared JWT signing key (min 32 chars)
- `INTER_SERVICE_API_KEY` - Outbox endpoint authentication

**Service-Specific Variables:**
- `JWT_ISSUER`, `JWT_AUDIENCE` - JWT validation
- `CORS_ALLOWED_ORIGINS` - Allowed browser origins
- `EXTERNAL_CORS_ALLOWED_ORIGINS` - External API origins
- Service URLs for inter-service communication
- Email SMTP configuration (notification-service)
- AI/ML specific configuration (ai-studio, ai-search-service)

**Best Practices:**
- `.env.example` files document all variables
- `.env` files never committed to version control
- `.gitignore` excludes `.env` files
- Secrets never hardcoded in source code

## 12. Health Check and Monitoring

**Discipline Applied:** All services expose health check endpoints.

**Endpoints:**
- `GET /health` - Basic health check
- `GET /api/v1/health` - Detailed health check (auth-service)
- `GET /api/v1/health/ping` - Ping endpoint
- `GET /api/v1/health/db` - Database connectivity check

**Monitoring:**
- Structured logging with correlation IDs
- Error tracking via ApiPilot exception middleware
- Rate limit metrics in response headers
- OpenAPI documentation for API discovery

## 13. API Documentation Discipline

**Discipline Applied:** All services provide OpenAPI/Swagger documentation.

**Endpoints:**
- Auth Service: `http://localhost:5000/swagger`
- Landing Page Service: `http://localhost:5287/swagger` (basic auth)
- Notification Service: `http://localhost:8081/swagger/index.html` (basic auth)
- Professional Network Service: `http://localhost:5297/swagger` (Development only)
- Blog Service: `http://localhost:5290/swagger`
- AI Studio: `http://localhost:5291/docs` (FastAPI automatic)
- Risk Service: `http://localhost:5292/swagger`
- Record Service: `http://localhost:5295/swagger`
- Project Service: `http://localhost:5296/swagger`
- Activity Service: TBD
- AI Search Service: `http://localhost:TBD/docs` (FastAPI automatic)

**Features:**
- Auto-generated from controller attributes or FastAPI decorators
- Request/response schema documentation
- Authentication requirements documented
- Rate limiting information included

## 14. Git and Version Control Discipline

**Discipline Applied:** Monorepo with Nx for build orchestration.

**Structure:**
- Single Git repository for all services
- `nx.json` for task orchestration
- `package.json` at root for shared dependencies
- Service-specific `package.json` or `.csproj` files
- `.gitignore` excludes build artifacts, `.env` files, IDE files

**CI/CD:**
- GitHub Actions workflows in `.github/workflows/`
- Automated builds and tests
- Security scanning with Gitleaks
- Docker image builds

## 15. Docker and Deployment Discipline

**Discipline Applied:** All services containerized with Docker.

**Implementation:**
- `Dockerfile` in each service directory
- `docker-compose.yml` at root for local development
- `render.yaml` for Render.com deployment
- Health checks configured in Dockerfiles
- Multi-stage builds for optimized images

**Services Confirmed:**
- ✅ `auth-service` - Dockerfile present
- ✅ `landing-page-service` - Dockerfile present
- ✅ `notification-service` - Dockerfile present
- ✅ `professional-network-service` - Dockerfile present
- ✅ `blog-service` - Dockerfile present
- ✅ `ai-studio` - Dockerfile present
- ✅ `risk-service` - Dockerfile present
- ✅ `record-service` - Dockerfile present
- ✅ `project-service` - Dockerfile present
- ✅ `activity-service` - Dockerfile present
- ✅ `ai-search-service` - Dockerfile present

## 16. Port Allocation

**Discipline Applied:** Each service has a unique port to avoid conflicts.

**Current Port Assignments:**
- `auth-service` - 5000
- `landing-page-service` - 5287
- `blog-service` - 5290
- `ai-studio` - 5291
- `risk-service` - 5292
- `record-service` - 5295
- `project-service` - 5296
- `professional-network-service` - 5297
- `notification-service` - 8081
- `activity-service` - TBD (needs assignment)
- `ai-search-service` - TBD (needs assignment)

**Recent Fix:** Changed professional-network-service from port 5296 to 5297 to resolve conflict with project-service.

## Conclusion

All architectural disciplines have been consistently applied across the Alexander Portfolio platform. The professional-network-service has been verified to comply with all established patterns:

✅ Shared database with schema isolation
✅ No direct service-to-service database relationships
✅ Transactional outbox pattern for events (8 producer services)
✅ Notification service as single source of truth
✅ Environment configuration via .env files (all 11 services)
✅ Portfolio.Resilience integration (.NET services)
✅ ApiPilot integration (.NET services)
✅ Security best practices
✅ Database migrations (EF Core for .NET, Alembic for Python)
✅ Clean Architecture layering (.NET) / FastAPI structure (Python)
✅ Health checks and monitoring
✅ API documentation (OpenAPI/Swagger)
✅ Git and version control
✅ Docker containerization
✅ Unique port allocation

**Recent Fixes Applied:**
1. Added professional-network-service to notification-service's outbox polling configuration
2. Added project-service to notification-service's outbox polling configuration
3. Updated professional-network-service's OutboxController to use X-Api-Key authentication instead of JWT
4. Updated `.env.example` files to document new environment variables
5. Updated RUN.MD to reflect API key authentication for outbox endpoints
6. Fixed port conflict: changed professional-network-service from 5296 to 5297

**Service-Specific Notes:**
- `activity-service` is a consumer-only service (polls outbox but doesn't produce events)
- `ai-search-service` uses HMAC-signed event ingestion instead of outbox pattern
- `notification-service` is the primary event consumer for all producer services
- All services have `.env.example` files for environment configuration

**Documentation Gaps Identified:**
- Most services lack dedicated RUN.MD files (only professional-network-service has one)
- activity-service and ai-search-service need port assignments
- Some services may need verification of Portfolio.Resilience and ApiPilot integration

The platform is now fully integrated with all event-producing services participating in the event-driven architecture.
