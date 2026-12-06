# Professional Network Service - Run Instructions

## Prerequisites

- .NET 8 SDK
- PostgreSQL database
- Redis server
- Environment variables configured

## Environment Setup

1. Copy `.env.example` to `.env` and fill in the required values:

```bash
cp .env.example .env
```

2. Required environment variables:
   - `JWT_SECRET` - Minimum 32 characters, high entropy
   - `DATABASE_URL` - PostgreSQL connection string
   - `REDIS_URL` - Redis connection string
   - `INTER_SERVICE_API_KEY` - API key for outbox endpoints (must match notification-service)

3. Optional environment variables:
   - `JWT_ISSUER` - JWT issuer (default: professional-network-service)
   - `JWT_AUDIENCE` - JWT audience (default: professional-network-service)
   - `JWT_EXPIRY_MINUTES` - JWT token expiry (default: 60)
   - `CORS_ALLOWED_ORIGINS` - Comma-separated allowed origins
   - `EXTERNAL_CORS_ALLOWED_ORIGINS` - Comma-separated external origins
   - `ASPNETCORE_ENVIRONMENT` - Environment (Development/Production)
   - `ASPNETCORE_URLS` - Server URLs (default: http://localhost:5297)

## Database Setup

1. Create the database:
```sql
CREATE DATABASE professional_network;
```

2. Run migrations:
```bash
dotnet ef database update
```

## Running the Service

### Development
```bash
dotnet run --project ProfessionalNetworkService.API
```

### Production
```bash
ASPNETCORE_ENVIRONMENT=Production dotnet run --project ProfessionalNetworkService.API
```

## API Endpoints

### Public Endpoints
- `GET /api/recommendations` - List recommendations
- `GET /api/recommendations/featured` - Featured recommendations
- `GET /api/recommendations/{id}` - Get recommendation by ID
- `GET /api/recommendations/testimonials` - List testimonials
- `GET /api/recommendations/endorsements` - List endorsements
- `GET /api/recommendations/mentors` - List mentors
- `GET /api/recommendations/peers` - List peers
- `GET /api/recommendations/people` - List people
- `GET /api/career-matrix/skills` - List skills
- `GET /api/career-matrix/experiences` - List experiences
- `GET /api/career-matrix/certifications` - List certifications
- `GET /api/career-matrix/learning-goals` - List learning goals
- `GET /api/career-matrix/skill-groups` - List skill groups

### Authenticated Endpoints
- `POST /api/recommendations/submit` - Submit recommendation
- `GET /api/recommendations/my` - Get user's recommendations

### Admin Endpoints (Requires Admin role)
- `POST /api/recommendations` - Create recommendation
- `PUT /api/recommendations/{id}` - Update recommendation
- `DELETE /api/recommendations/{id}` - Delete recommendation
- `POST /api/recommendations/{id}/approve` - Approve recommendation
- `POST /api/recommendations/{id}/reject` - Reject recommendation
- `POST /api/recommendations/testimonials` - Create testimonial
- `PUT /api/recommendations/testimonials/{id}` - Update testimonial
- `DELETE /api/recommendations/testimonials/{id}` - Delete testimonial
- `POST /api/recommendations/endorsements` - Create endorsement
- `PUT /api/recommendations/endorsements/{id}` - Update endorsement
- `DELETE /api/recommendations/endorsements/{id}` - Delete endorsement
- `POST /api/recommendations/mentors` - Create mentor
- `PUT /api/recommendations/mentors/{id}` - Update mentor
- `DELETE /api/recommendations/mentors/{id}` - Delete mentor
- `POST /api/recommendations/peers` - Create peer
- `PUT /api/recommendations/peers/{id}` - Update peer
- `DELETE /api/recommendations/peers/{id}` - Delete peer
- `POST /api/recommendations/people` - Create person
- `PUT /api/recommendations/people/{id}` - Update person
- `DELETE /api/recommendations/people/{id}` - Delete person
- `POST /api/career-matrix/skills` - Create skill
- `PUT /api/career-matrix/skills/{id}` - Update skill
- `DELETE /api/career-matrix/skills/{id}` - Delete skill
- `POST /api/career-matrix/experiences` - Create experience
- `PUT /api/career-matrix/experiences/{id}` - Update experience
- `DELETE /api/career-matrix/experiences/{id}` - Delete experience
- `POST /api/career-matrix/certifications` - Create certification
- `PUT /api/career-matrix/certifications/{id}` - Update certification
- `DELETE /api/career-matrix/certifications/{id}` - Delete certification
- `POST /api/career-matrix/learning-goals` - Create learning goal
- `PUT /api/career-matrix/learning-goals/{id}` - Update learning goal
- `DELETE /api/career-matrix/learning-goals/{id}` - Delete learning goal
- `POST /api/career-matrix/skill-groups` - Create skill group
- `PUT /api/career-matrix/skill-groups/{id}` - Update skill group
- `DELETE /api/career-matrix/skill-groups/{id}` - Delete skill group

### Service Endpoints (Requires X-Api-Key header)
- `GET /api/v1/outbox/pending` - Get pending outbox messages (Header: `X-Api-Key: <INTER_SERVICE_API_KEY>`)
- `POST /api/v1/outbox/ack` - Acknowledge outbox messages (Header: `X-Api-Key: <INTER_SERVICE_API_KEY>`)

## Security Features

- JWT Bearer authentication
- Role-based authorization (Admin, Service)
- Rate limiting (100 requests per minute)
- CORS protection
- Security headers (X-Content-Type-Options, X-Frame-Options, etc.)
- HTTPS enforcement
- Input validation on all endpoints
- SQL injection protection via EF Core
- Soft delete pattern

## Monitoring

- Health check: `GET /health`
- OpenAPI docs: `GET /swagger` (Development only)

## Troubleshooting

### Database Connection Issues
- Verify `DATABASE_URL` is correctly formatted
- Ensure PostgreSQL is running
- Check database exists

### Redis Connection Issues
- Verify `REDIS_URL` is correct
- Ensure Redis is running
- Check Redis password if required

### JWT Issues
- Verify `JWT_SECRET` is at least 32 characters
- Ensure JWT tokens are valid and not expired
- Check JWT issuer and audience match

### Rate Limiting
- Default: 100 requests per minute per IP
- Returns 429 Too Many Requests when exceeded
- Adjust in Program.cs if needed
