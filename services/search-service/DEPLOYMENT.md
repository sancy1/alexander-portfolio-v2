# Search Service Production Deployment Guide

## Overview

This guide covers production deployment of the Search Service microservice.

## Prerequisites

- Docker and Docker Compose installed
- PostgreSQL 15+ with pg_trgm extension
- Redis 7+
- .NET 10.0 runtime (for local development)

## Environment Variables

Create a `.env` file with the following variables:

```bash
# Database
DATABASE_URL=postgresql://user:password@host:5432/database?sslmode=require

# JWT Authentication
JWT_SECRET=your-secure-jwt-secret-key-here
JWT_ISSUER=search-service
JWT_AUDIENCE=portfolio-api

# Redis
REDIS_URL=redis://redis:6379

# CORS
CORS_ALLOWED_ORIGINS=https://yourdomain.com,https://www.yourdomain.com
EXTERNAL_CORS_ALLOWED_ORIGINS=

# Inter-service communication
INTER_SERVICE_API_KEY=your-inter-service-api-key
```

## Database Setup

1. **Create PostgreSQL database:**
```sql
CREATE DATABASE search_service;
```

2. **Enable required extensions:**
```sql
CREATE EXTENSION IF NOT EXISTS pg_trgm;
CREATE EXTENSION IF NOT EXISTS unaccent;
```

3. **Run migrations:**
```bash
dotnet ef database update --project SearchService.Infrastructure --startup-project SearchService.API
```

## Docker Deployment

### Build and Run

```bash
# Build the image
docker build -t search-service:latest .

# Run with docker-compose
docker-compose up -d
```

### Health Checks

The service exposes three health check endpoints:

- `/health/live` - Liveness probe (service is running)
- `/health/ready` - Readiness probe (service is ready for traffic)
- `/health` - Detailed health check with all dependencies

### Monitoring

Monitor the following metrics:

- **Database connectivity** - Check `/health/ready`
- **Redis connectivity** - Check `/health/ready`
- **Search performance** - Monitor search response times
- **Indexing queue** - Check outbox message processing

## Production Checklist

- [ ] Set strong JWT_SECRET (minimum 32 characters)
- [ ] Configure proper CORS origins
- [ ] Enable HTTPS in production
- [ ] Set up database backups
- [ ] Configure Redis persistence
- [ ] Set up monitoring and alerting
- [ ] Configure log aggregation
- [ ] Set up rate limiting appropriately
- [ ] Test health check endpoints
- [ ] Verify database migrations

## Scaling

### Horizontal Scaling

The service is stateless and can be scaled horizontally:

```bash
docker-compose up -d --scale search-service=3
```

### Database Optimization

- Ensure proper indexes are created
- Monitor query performance
- Consider read replicas for high traffic

### Redis Optimization

- Configure Redis persistence (AOF/RDB)
- Set appropriate memory limits
- Monitor Redis memory usage

## Troubleshooting

### Service won't start

1. Check environment variables are set correctly
2. Verify database connectivity
3. Check Redis connectivity
4. Review application logs

### Health checks failing

1. Check `/health` endpoint for detailed status
2. Verify database connection string
3. Verify Redis connection string
4. Check network connectivity between services

### Search not working

1. Verify database migrations are applied
2. Check if documents are indexed
3. Review search service logs
4. Test search endpoints manually

## Security Considerations

- Never commit secrets to version control
- Use environment variables for sensitive data
- Rotate JWT secrets regularly
- Implement proper CORS policies
- Use HTTPS in production
- Implement rate limiting
- Monitor for suspicious activity

## Performance Tuning

### Database

- Ensure indexes are properly configured
- Monitor slow queries
- Consider connection pooling

### Redis

- Configure appropriate TTL for cached data
- Monitor memory usage
- Consider Redis Cluster for high availability

### Application

- Monitor memory usage
- Configure appropriate thread pool sizes
- Implement caching where appropriate
