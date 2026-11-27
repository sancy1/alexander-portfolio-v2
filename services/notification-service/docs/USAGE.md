# Notification Service Usage

The notification service consumes events from auth-service and other services, stores user notifications in PostgreSQL, maintains unread state in Redis when available, and broadcasts new notifications over WebSocket.

## Start the service

From `services/notification-service`:

```powershell
go run ./cmd/api
```

The default HTTP address is `http://localhost:8081`.

## Swagger

Open:

```text
http://localhost:8081/swagger/index.html
```

In production, Swagger requires the Basic Authentication credentials configured by `SWAGGER_ADMIN_USER` and `SWAGGER_ADMIN_PASSWORD`.

Use the **Authorize** button and enter:

```text
Bearer <JWT returned by auth-service>
```

The service accepts auth-service ASP.NET Core JWT claims, including the Microsoft `nameidentifier` claim for the user UUID and the Microsoft role claim or `type` claim for the user type. The configured issuer must match `JWT_ISSUER` and the configured audience must match `JWT_AUDIENCE` (default: `portfolio-api`).

### API-based event ingest endpoint

This service also exposes an internal HTTP ingest endpoint used by the new API-driven outbox design:

```http
POST /api/v1/events/ingest
Content-Type: application/json
```

Example body:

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

This endpoint is not protected by JWT because it is an internal service ingestion path; instead, the upstream auth-service calls it through the pull-based outbox workflow or an internal direct call.

## Operational checks

```powershell
Invoke-WebRequest http://localhost:8081/health
Invoke-WebRequest http://localhost:8081/ready
Invoke-WebRequest http://localhost:8081/api/v1/ping
Invoke-WebRequest http://localhost:8081/ws/metrics
Invoke-WebRequest http://localhost:8081/metrics
```

`/health` reports PostgreSQL, Redis, and application readiness state. `/ready` requires the database to be available. Redis may be reported down while the service continues with degraded cache behavior.

## Authenticated API checks

Set a token returned by auth-service. Do not commit or share tokens.

```powershell
$headers = @{ Authorization = "Bearer <JWT>" }

Invoke-WebRequest `
  -Uri "http://localhost:8081/api/v1/notifications?page=1&pageSize=20" `
  -Headers $headers

Invoke-WebRequest `
  -Uri "http://localhost:8081/api/v1/notifications/unread-count" `
  -Headers $headers
```

The notification list defaults to page 1 with 20 items when `page` and `pageSize` are omitted. Analytics dates must use zero-padded `YYYY-MM-DD` values, for example `2026-05-05` and `2026-08-26`.

The authenticated API also provides notification state changes, preferences, device registration, and admin analytics. Swagger is the complete executable reference for their request bodies and responses.

## Verify an auth-service outbox event end to end

1. Start notification-service and confirm `/health` and `/ready` return success.
2. Log in through auth-service and retain the returned JWT.
3. Call the notification list and unread-count endpoints with that JWT.
4. Open a WebSocket using `ws://localhost:8081/ws?token=<JWT>`.
5. Trigger a user or admin action in auth-service that creates an outbox row.
6. Confirm the notification-service polls the auth-service outbox, stores the event in `inbox_messages`, inserts the notification into PostgreSQL, increases unread count, and pushes the message over the WebSocket if the user is connected.

The event envelope used by the API-based ingestion flow still contains `eventId`, `eventType`, `sourceService`, `timestamp`, `version`, `userId`, `userType`, and `payload`. For auth-service, use an event type such as `admin.loggedin`, `admin.loggedout`, `user.loggedin`, or `security.failed_login`, and `sourceService: "auth-service"`. A matching active row must exist in `event_routing_config`.

Example envelope:

```json
{
  "eventId": "event-uuid",
  "eventType": "admin.loggedin",
  "sourceService": "auth-service",
  "timestamp": "2026-08-26T20:00:00Z",
  "version": "1.0",
  "userId": "11adabcd-664f-4c08-94f2-400b603d4bef",
  "userType": "admin",
  "payload": {
    "username": "example",
    "loginMethod": "password",
    "clientIp": "127.0.0.1",
    "userAgent": "Postman"
  }
}
```

Events with a missing or invalid top-level `userId` are skipped because notifications must be scoped to a user.
