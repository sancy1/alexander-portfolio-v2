# Search Service

A dedicated microservice for site-wide search across the Alexander Portfolio platform.

## Features

- **Full-text search** with PostgreSQL tsvector
- **Fuzzy matching** with pg_trgm
- **Relevance ranking** with popularity and recency signals
- **Category facets** with counts
- **Search suggestions** and typo recovery
- **Search analytics** and click tracking
- **Dynamic content type registration** for extensibility
- **Transactional outbox pattern** for reliable indexing
- **Redis caching** for performance
- **JWT authentication** and role-based authorization
- **Rate limiting** and security headers
- **ApiPilot integration** for API management
- **Portfolio.Resilience** for HTTP client resilience

## Architecture

The search service follows Clean Architecture principles:

- **API Layer**: Controllers, DTOs, middleware
- **Application Layer**: Services, interfaces, business logic
- **Domain Layer**: Entities, enums, value objects
- **Infrastructure Layer**: Database, repositories, external services

## Extensibility

New services can integrate with the search service by:

1. **Registering content types** via `POST /api/v1/search/content-types/`
2. **Publishing outbox events** when content changes
3. **Providing indexing adapters** for custom content extraction

See `docs/SEARCH_SERVICE_IMPLEMENTATION_PLAN.md` for detailed integration guide.

## Quick Start

1. **Set up environment variables**:
   ```bash
   cp SearchService.API/.env.example SearchService.API/.env
   # Edit .env with your configuration
   ```

2. **Run database migrations**:
   ```bash
   cd services/search-service
   dotnet ef database update --project SearchService.Infrastructure --startup-project SearchService.API
   ```

3. **Run the service**:
   ```bash
   cd SearchService.API
   dotnet run
   ```

The service will be available at `http://localhost:5298`

## API Documentation

Once running, visit:
- Swagger UI: `http://localhost:5298/swagger`
- Health check: `http://localhost:5298/health`

## Database Schema

The service uses the following tables:
- `search_documents` - Indexed content
- `search_events` - Search analytics
- `search_click_events` - Click tracking
- `search_index_outbox` - Indexing queue
- `recently_viewed` - User page views
- `recent_searches` - User search history
- `search_synonyms` - Query expansion
- `search_content_types` - Dynamic content type registry

## Environment Variables

See `SearchService.API/.env.example` for all configuration options.

## Docker

Build and run with Docker:

```bash
docker build -t search-service .
docker run -p 5298:5298 --env-file SearchService.API/.env search-service
```

## Testing

Run tests:

```bash
dotnet test
```

## Monitoring

Health check endpoint: `GET /health`

Admin endpoints (require Admin role):
- `GET /api/v1/admin/search/health` - Indexing health
- `GET /api/v1/admin/search/analytics` - Search analytics

## License

Part of the Alexander Portfolio platform.
