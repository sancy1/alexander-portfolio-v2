📘 Notification Service API Documentation: Core Operations

1. Health Check & Observability
   These endpoints allow your infrastructure (like Kubernetes, Docker, or Load Balancers) to verify that your service is alive and the database connection is stable.

Endpoint: /health
http://localhost:8081/health

Method: GET

Purpose: Deep health check of the service and the Neon database backend.

Success Response: 200 OK

Error Response: 503 Service Unavailable (if DB latency is too high or connectivity is lost).

Example Body:

JSON
{
"status": "healthy",
"database": {
"connected": true,
"latency_ms": 282,
"open_conns": 5,
"idle_conns": 2
},
"service": "notification-service",
"environment": "production"
}
Endpoint: /ready

Method: GET

Purpose: Readiness probe. Tells the load balancer if the service is fully booted and ready to start accepting high-traffic requests.

Success Response: 200 OK

---

## SWAGGER DOCUMENTATION

## Swagger Documentation

```text
http://localhost:8081/swagger/index.html
```

Production example:

```text
https://notification-service-zpcp.onrender.com/swagger/index.html
```

Development: the UI should load immediately.

Production: if you want to test the production security locally, temporarily set `APP_ENV=production` in your `.env` file and restart. You will be prompted for a username/password before the Swagger UI renders.

### JWT header examples

All user-facing endpoints require a bearer token from auth-service.

```http
Authorization: Bearer <JWT>
```

Example PowerShell:

```powershell
$headers = @{ Authorization = "Bearer <JWT returned by auth-service>" }
Invoke-WebRequest -Uri "http://localhost:8081/api/v1/notifications" -Headers $headers
```

### HTTP event ingest example

The notification-service accepts a direct HTTP event envelope for the API-driven outbox model.

```http
POST /api/v1/events/ingest
Content-Type: application/json
```

```json
{
  "eventId": "0f4cf74d-0d36-4c15-a182-8f4d4d90d4c3",
  "eventType": "admin.loggedin",
  "sourceService": "auth-service",
  "timestamp": "2026-09-01T10:15:00Z",
  "version": "1.0",
  "userId": "11adabcd-664f-4c08-94f2-400b603d4bef",
  "userType": "admin",
  "payload": {
    "username": "alexander",
    "loginMethod": "password",
    "clientIp": "127.0.0.1",
    "userAgent": "PostmanRuntime/7.0"
  }
}
```

### Current internal flow

Auth-service writes events to its own outbox table. The notification-service polls auth-service over HTTP, stores each unique event in `inbox_messages`, and acknowledges completion through the auth-service outbox API. This keeps the system at-least-once and idempotent without Kafka or RabbitMQ in the delivery path.
