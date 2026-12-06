# Search Service

A dedicated microservice for site-wide search across the Alexander Portfolio platform.

## Prerequisites

- .NET 10 SDK
- PostgreSQL 14+
- Redis 6+

## Environment Variables

Copy `.env.example` to `.env` and configure:

### Required
- `JWT_SECRET` - JWT signing key (minimum 32 characters, shared with other services)
- `DATABASE_URL` - PostgreSQL connection string
- `REDIS_URL` - Redis connection string
- `INTER_SERVICE_API_KEY` - API key for inter-service communication (required for `/api/v1/index/events` and `/api/v1/outbox/*`; must match producers)

### Optional
- `ASPNETCORE_ENVIRONMENT` - Environment (Development/Production)
- `ASPNETCORE_URLS` - Server URLs (default: http://localhost:5298)
- `JWT_ISSUER` - JWT issuer (default: search-service)
- `JWT_AUDIENCE` - JWT audience (default: portfolio-api)
- `JWT_EXPIRY_MINUTES` - Token expiry (default: 60)
- `CORS_ALLOWED_ORIGINS` - Allowed CORS origins
- `EXTERNAL_CORS_ALLOWED_ORIGINS` - External CORS origins

## Database Setup

1. Ensure PostgreSQL is running
2. Create the database or use existing shared database
3. Run migrations:
   ```bash
   dotnet ef database update --project SearchService.Infrastructure --startup-project SearchService.API
   ```

## Running the Service

### Development
```bash
cd services/search-service/SearchService.API
dotnet run
```

### Production
```bash
dotnet publish -c Release
dotnet SearchService.API.dll
```

## API Endpoints

### Public Endpoints
- `GET /api/v1/search/` - Search with query, category, pagination
- `GET /api/v1/search/suggestions/` - Get search suggestions
- `GET /api/v1/search/popular/` - Get popular searches
- `GET /api/v1/search/facets/` - Get category facets
- `POST /api/v1/search/events/` - Record search events
- `POST /api/v1/search/history/view/` - Record page views
- `GET /api/v1/search/content-types/` - Get registered content types
- `GET /api/v1/search/history/viewed` - Get recently viewed items (user or `X-Session-Id`)

### Authenticated Endpoints
- `GET /api/v1/search/recent/` - Get recent searches (requires auth)
- `DELETE /api/v1/search/history/` - Clear search history (requires auth)

### Admin Endpoints (Requires Admin role)
- `GET /api/v1/admin/search/health/` - Get indexing health
- `POST /api/v1/admin/search/reindex/` - Trigger reindexing
- `POST /api/v1/admin/search/reindex/{entityType}/{entityId}` - Reindex specific document
- `GET /api/v1/admin/search/analytics/` - Get search analytics
- `GET /api/v1/admin/search/zero-results/` - Get zero-result queries

### Content Type Management (Requires Service or Admin role)
- `POST /api/v1/search/content-types/` - Register content type
- `PUT /api/v1/search/content-types/{id}` - Update content type
- `DELETE /api/v1/search/content-types/{id}` - Delete content type (Admin only)

### Service Endpoints (Requires X-Api-Key header)
- `POST /api/v1/index/events` - Ingest indexing events (create/update/delete) into the outbox
- `GET /api/v1/outbox/pending` - Get pending outbox messages
- `POST /api/v1/outbox/ack` - Acknowledge outbox messages

## Health Check

- `GET /health/live` - Liveness probe
- `GET /health/ready` - Readiness probe (checks database + Redis)
- `GET /health` - Overall health check

## Monitoring

The service exposes health checks for monitoring. Configure your monitoring system to check:
- `/health/live` - Liveness
- `/health/ready` - Readiness (database + Redis)
- `/api/v1/admin/search/health` - Detailed indexing health (requires admin auth)

## Troubleshooting

### Database Connection Issues
- Verify `DATABASE_URL` is correct
- Ensure PostgreSQL is running and accessible
- Check firewall rules

### Redis Connection Issues
- Verify `REDIS_URL` is correct
- Ensure Redis is running and accessible
- Check firewall rules

### JWT Authentication Issues
- Verify `JWT_SECRET` is set and matches other services
- Check token expiry settings
- Ensure JWT issuer/audience match

### Search Not Working
- Check indexing health: `GET /api/v1/admin/search/health`
- Verify content types are registered
- Check outbox messages are being processed
- Review logs for errors

## Extensibility

New services can integrate with the search service by:

1. **Registering content types**: `POST /api/v1/search/content-types/`
2. **Publishing index events**: `POST /api/v1/index/events` with `X-Api-Key` header when content changes (create/update/delete)
3. **Providing indexing adapter** (optional): For complex content extraction — adapters live in `SearchService.Infrastructure/Indexing/Adapters/`

See `docs/SEARCH_SERVICE_IMPLEMENTATION_PLAN.md` for detailed integration guide.
