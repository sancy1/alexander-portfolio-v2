# Notification-Service Security Audit Report

**Audit Date**: 2026-11-26  
**Service**: Notification-Service (Go/Gin microservice)  
**Scope**: Full codebase security review — authentication, authorization, injection, data exposure, configuration  
**Methodology**: Static code analysis, route mapping, middleware review, repository inspection

---

## Executive Summary

The Notification-Service has **2 CRITICAL** and **4 HIGH** severity vulnerabilities that require immediate remediation. The most severe issues are:

1. **Unauthenticated event query endpoints** exposing all user events and sensitive payloads
2. **Unauthenticated event ingest endpoint** allowing arbitrary event injection
3. **API key authentication bypass** when `INTER_SERVICE_API_KEY` is not configured
4. **Hardcoded Swagger admin password** in source code

Additionally, several medium and low severity issues were identified related to WebSocket security, input validation, and configuration.

---

## CRITICAL Findings

### C-1: Unauthenticated Event Query Endpoints (Mass Data Exposure)

**Severity**: CRITICAL  
**CVSS Estimate**: 9.1 (Critical)  
**Location**: `internal/api/routes/routes.go:98-102`

#### Description

The event query endpoints `GET /api/v1/events` and `GET /api/v1/events/:eventId` are registered **before** the JWT authentication middleware is applied. This makes them completely public, allowing any unauthenticated attacker to query the central event store.

#### Evidence

```go
// routes.go:95-115
v1.POST("/events/ingest", eventIngestHandler.Ingest)  // Line 95 - BEFORE auth

events := v1.Group("/events")  // Lines 98-102 - BEFORE auth
{
    events.GET("", eventQueryHandler.GetEvents)
    events.GET("/:eventId", eventQueryHandler.GetEventByID)
}

outbox := v1.Group("/outbox")  // Lines 105-111 - BEFORE JWT auth
outbox.Use(middleware.APIKeyAuth())
{
    outbox.GET("/pending", outboxHandler.GetPending)
    outbox.POST("/ack", outboxHandler.Acknowledge)
    outbox.GET("/status", outboxHandler.GetConsumerStatus)
}

// Line 115 - JWT auth applied HERE
v1.Use(authMiddleware.Authenticate())
```

In Gin, `group.Use()` applies middleware only to routes registered **after** the `Use` call. Routes registered before are not affected.

#### Impact

An attacker can:
- Query all events for any user by `userId` parameter
- Query all events by `eventType` (e.g., `user.login`, `admin.password_changed`)
- Query all events by `sourceService`
- Retrieve specific events by UUID
- Access sensitive payload data including emails, IP addresses, user agents, and other PII

The `EventResponseDTO` includes:
- `UserID` — user's UUID
- `UserType` — user's role
- `Payload` — full event payload (may contain sensitive data)
- `Metadata` — event metadata

#### Proof of Concept

```bash
# Query all login events (no auth required)
curl http://localhost:8081/api/v1/events?eventType=user.login

# Query all events for a specific user
curl http://localhost:8081/api/v1/events?userId=550e8400-e29b-41d4-a716-446655440000

# Retrieve a specific event
curl http://localhost:8081/api/v1/events/550e8400-e29b-41d4-a716-446655440001
```

#### Remediation

Move the event query routes **after** the `v1.Use(authMiddleware.Authenticate())` call, or apply authentication middleware specifically to the events group:

```go
// Option 1: Move routes after auth middleware
v1.Use(authMiddleware.Authenticate())
{
    events := v1.Group("/events")
    {
        events.GET("", eventQueryHandler.GetEvents)
        events.GET("/:eventId", eventQueryHandler.GetEventByID)
    }
    // ... other protected routes
}

// Option 2: Apply auth to events group specifically
events := v1.Group("/events")
events.Use(authMiddleware.Authenticate())
{
    events.GET("", eventQueryHandler.GetEvents)
    events.GET("/:eventId", eventQueryHandler.GetEventByID)
}
```

Additionally, consider adding authorization checks to ensure users can only query their own events (unless admin).

---

### C-2: Unauthenticated Event Ingest Endpoint (Event Injection)

**Severity**: CRITICAL  
**CVSS Estimate**: 8.6 (High)  
**Location**: `internal/api/routes/routes.go:95`

#### Description

The `POST /api/v1/events/ingest` endpoint is registered before authentication middleware, making it publicly accessible. This allows any attacker to inject arbitrary events into the notification system.

#### Evidence

```go
// routes.go:95
v1.POST("/events/ingest", eventIngestHandler.Ingest)  // NO AUTH
```

The handler accepts any `EventEnvelope` without validation:

```go
// event_handler.go:61-74
func (h *IngestRequestHandler) Ingest(c *gin.Context) {
    var envelope dto.EventEnvelope
    if err := c.ShouldBindJSON(&envelope); err != nil {
        c.JSON(http.StatusBadRequest, gin.H{"error": "invalid event envelope", "details": err.Error()})
        return
    }

    if err := h.processor.ProcessEvent(c.Request.Context(), &envelope); err != nil {
        c.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
        return
    }

    c.JSON(http.StatusAccepted, gin.H{"status": "accepted", "eventId": envelope.EventID})
}
```

#### Impact

An attacker can:
- Inject fake events targeting any user ID
- Create notifications for arbitrary users
- Bypass rate limiting by injecting events directly
- Potentially trigger template injection if routing config is compromised
- Flood the system with malicious events

The `EventEnvelope` structure allows specifying:
- `userId` — target user
- `userType` — user role
- `eventType` — event type
- `payload` — arbitrary JSON payload

#### Proof of Concept

```bash
# Inject a fake "password changed" notification for any user
curl -X POST http://localhost:8081/api/v1/events/ingest \
  -H "Content-Type: application/json" \
  -d '{
    "eventId": "fake-event-123",
    "eventType": "user.password_changed",
    "sourceService": "auth-service",
    "timestamp": "2026-11-26T17:00:00Z",
    "version": "1.0",
    "userId": "550e8400-e29b-41d4-a716-446655440000",
    "userType": "social-user",
    "payload": {
      "email": "victim@example.com",
      "changedAt": "2026-11-26T17:00:00Z"
    }
  }'
```

#### Remediation

Apply authentication to the ingest endpoint. Since this is intended for inter-service communication, use API key authentication:

```go
// Option 1: Apply API key auth
v1.POST("/events/ingest", middleware.APIKeyAuth(), eventIngestHandler.Ingest)

// Option 2: Move after JWT auth (if only authenticated services should ingest)
v1.Use(authMiddleware.Authenticate())
v1.POST("/events/ingest", eventIngestHandler.Ingest)
```

Additionally, validate the `sourceService` field to ensure it matches known services.

---

## HIGH Findings

### H-1: API Key Authentication Bypass When Key Not Set

**Severity**: HIGH  
**CVSS Estimate**: 7.5 (High)  
**Location**: `internal/api/middleware/apikey.go:25-30`

#### Description

The `APIKeyAuth` middleware allows all requests through if the `INTER_SERVICE_API_KEY` environment variable is not set. This is a fail-open design that creates a critical security gap.

#### Evidence

```go
// apikey.go:24-30
expectedKey := os.Getenv("INTER_SERVICE_API_KEY")
if expectedKey == "" {
    // If not set, allow all requests (for development)
    c.Next()
    return
}
```

#### Impact

If `INTER_SERVICE_API_KEY` is not configured (which can happen in production due to misconfiguration), all outbox endpoints become publicly accessible:
- `GET /api/v1/outbox/pending` — retrieve pending messages
- `POST /api/v1/outbox/ack` — acknowledge messages
- `GET /api/v1/outbox/status` — get consumer status

An attacker could:
- Read all pending outbox messages (containing notification data)
- Acknowledge messages to prevent processing
- Enumerate consumer status and message flow

#### Remediation

Change to fail-closed design:

```go
expectedKey := os.Getenv("INTER_SERVICE_API_KEY")
if expectedKey == "" {
    // Fail closed - reject all requests if API key not configured
    c.JSON(http.StatusServiceUnavailable, gin.H{
        "error":   "service_misconfigured",
        "message": "API key authentication not configured",
    })
    c.Abort()
    return
}
```

Alternatively, add an explicit environment check:

```go
if os.Getenv("APP_ENV") == "production" && expectedKey == "" {
    // Reject in production if not configured
    c.JSON(http.StatusServiceUnavailable, gin.H{
        "error":   "service_misconfigured",
        "message": "API key authentication not configured for production",
    })
    c.Abort()
    return
}
```

---

### H-2: Hardcoded Swagger Admin Password

**Severity**: HIGH  
**CVSS Estimate**: 7.2 (High)  
**Location**: `internal/config/config.go:164`

#### Description

A hardcoded default password for Swagger UI access is embedded in the source code.

#### Evidence

```go
// config.go:164
viper.SetDefault("swagger.admin_password", "swagger-secure-password-2026")
```

#### Impact

If `SWAGGER_ADMIN_PASSWORD` environment variable is not set, the default password "swagger-secure-password-2026" is used. This password:
- Is visible in source code (public repository risk)
- Is weak and predictable
- Grants access to Swagger UI which exposes all API endpoints and schemas

In production mode (`cfg.App.Env == "production"`), Swagger UI requires Basic Auth. If the default password is used, an attacker can access the API documentation.

#### Remediation

Remove the hardcoded default and require explicit configuration:

```go
// Remove this line:
// viper.SetDefault("swagger.admin_password", "swagger-secure-password-2026")

// Add validation in Load() or main.go:
if cfg.App.Env == "production" && cfg.Swagger.AdminPassword == "" {
    return nil, fmt.Errorf("SWAGGER_ADMIN_PASSWORD must be set in production")
}
```

---

### H-3: WebSocket CheckOrigin Allows All Origins

**Severity**: HIGH  
**CVSS Estimate**: 6.5 (Medium-High)  
**Location**: `internal/api/handlers/websocket_handler.go:55-56`

#### Description

The WebSocket upgrader is configured to accept connections from any origin, enabling cross-origin WebSocket hijacking attacks.

#### Evidence

```go
// websocket_handler.go:53-56
upgrader: websocket.Upgrader{
    ReadBufferSize:  1024,
    WriteBufferSize: 1024,
    CheckOrigin: func(r *http.Request) bool {
        return true // Allow all origins for development (configure securely in production)
    },
},
```

#### Impact

An attacker can:
- Create a malicious website that connects to the WebSocket endpoint
- Hijack user sessions by stealing JWT tokens from query parameters
- Receive real-time notifications intended for the victim
- Perform actions on behalf of the victim

The WebSocket endpoint uses JWT tokens passed as query parameters (`?token=...`), which are easily accessible to cross-origin attackers.

#### Remediation

Implement proper origin validation:

```go
CheckOrigin: func(r *http.Request) bool {
    origin := r.Header.Get("Origin")
    allowedOrigins := []string{
        "https://yourdomain.com",
        "https://app.yourdomain.com",
    }
    for _, allowed := range allowedOrigins {
        if origin == allowed {
            return true
        }
    }
    return false
},
```

Alternatively, use environment-based configuration:

```go
allowedOrigins := strings.Split(os.Getenv("ALLOWED_ORIGINS"), ",")
CheckOrigin: func(r *http.Request) bool {
    origin := r.Header.Get("Origin")
    for _, allowed := range allowedOrigins {
        if strings.TrimSpace(allowed) == origin {
            return true
        }
    }
    return false
},
```

---

### H-4: JWT Token in WebSocket Query Parameter

**Severity**: HIGH  
**CVSS Estimate**: 6.1 (Medium)  
**Location**: `internal/api/handlers/websocket_handler.go:74`

#### Description

JWT tokens are passed as query parameters for WebSocket authentication, which exposes them to logging and browser history.

#### Evidence

```go
// websocket_handler.go:74
token := c.Query("token")
if token == "" {
    c.JSON(http.StatusUnauthorized, gin.H{
        "error":   "unauthorized",
        "message": "Token query parameter is required",
    })
    return
}
```

#### Impact

JWT tokens in query parameters are:
- Logged in server access logs
- Stored in browser history
- Visible in proxy logs
- Potentially leaked in Referer headers
- Accessible to browser extensions

An attacker who gains access to logs or browser history can steal valid JWT tokens.

#### Remediation

Use a more secure authentication method for WebSocket:

**Option 1: Use Sec-WebSocket-Protocol header**
```go
// Client sends: Sec-WebSocket-Protocol: bearer, <token>
// Server reads from header instead of query param
```

**Option 2: Use first message authentication**
```go
// Client connects without token, then sends auth message
// Server validates and upgrades connection
```

**Option 3: Use cookie-based authentication**
```go
// Since JWT is already in HttpOnly cookie, use it for WebSocket too
// Check cookie instead of query param
```

---

## MEDIUM Findings

### M-1: Missing Input Validation on Multiple Endpoints

**Severity**: MEDIUM  
**CVSS Estimate**: 5.3 (Medium)  
**Location**: `internal/api/handlers/preference_handler.go`, `device_handler.go`

#### Description

Multiple handlers use `ShouldBindJSON` directly instead of the `BindAndValidate` helper, bypassing validation tags defined in DTOs.

#### Evidence

```go
// preference_handler.go:128
if err := c.ShouldBindJSON(&req); err != nil {
    c.JSON(http.StatusBadRequest, gin.H{"error": "invalid_request", "message": "Invalid request body"})
    return
}
// Missing: validators.BindAndValidate(c, &req)
```

Affected endpoints:
- `PUT /api/v1/preferences` — UpdatePreferences
- `PATCH /api/v1/preferences/mute/service` — MuteService
- `PATCH /api/v1/preferences/unmute/service` — UnmuteService
- `PATCH /api/v1/preferences/mute/type` — MuteNotificationType
- `PATCH /api/v1/preferences/quiet-hours` — UpdateQuietHours
- `PATCH /api/v1/preferences/digest` — UpdateDigest
- `POST /api/v1/devices/register` — RegisterDevice

#### Impact

Invalid data can be stored:
- Invalid email addresses in `emailAddress`
- Invalid webhook URLs in `webhookUrl`
- Invalid timezone strings in `quietHoursTimezone`
- Invalid time formats in `quietHoursStart`/`quietHoursEnd`
- Invalid digest frequencies
- Invalid device types and push providers

This can lead to:
- Database constraint violations
- Application errors when processing invalid data
- Potential injection if invalid data is used in queries

#### Remediation

Replace `ShouldBindJSON` with `BindAndValidate`:

```go
// Before
if err := c.ShouldBindJSON(&req); err != nil {
    c.JSON(http.StatusBadRequest, gin.H{"error": "invalid_request", "message": "Invalid request body"})
    return
}

// After
if !validators.BindAndValidate(c, &req) {
    return
}
```

---

### M-2: Rate Limiter Fails Open on Redis Errors

**Severity**: MEDIUM  
**CVSS Estimate**: 5.0 (Medium)  
**Location**: `internal/application/services/rate_limiter.go`

#### Description

The rate limiter returns `true` (allow request) when Redis operations fail, creating a fail-open design.

#### Evidence

```go
// rate_limiter.go (from previous review)
if err != nil {
    // Fail open - allow request if Redis is down
    return true, nil
}
```

#### Impact

If Redis is unavailable or experiencing errors:
- Rate limiting is completely bypassed
- Attackers can flood the system with events
- No protection against abuse or DoS

#### Remediation

Consider fail-closed for critical rate limits, or implement a fallback mechanism:

```go
if err != nil {
    // Log error and consider fail-closed for sensitive operations
    logger.Error("Rate limiter Redis error", zap.Error(err))
    // Option 1: Fail closed for critical limits
    // return false, err
    // Option 2: Use in-memory fallback
    // return r.checkInMemoryLimit(ctx, scope, key, limit)
    return true, nil // Current behavior
}
```

---

### M-3: Logger Hardcoded to Development Mode

**Severity**: MEDIUM  
**CVSS Estimate**: 4.3 (Medium)  
**Location**: `cmd/api/main.go:34`

#### Description

The logger is initialized with hardcoded "development" mode regardless of the actual environment.

#### Evidence

```go
// main.go:34
if err := logger.Init("development"); err != nil {
    panic("Failed to initialize logger: " + err.Error())
}
```

#### Impact

In production:
- Logs are in development format (more verbose, colored output)
- Potentially leaks sensitive information in debug logs
- Makes log parsing and analysis more difficult
- Performance impact from verbose logging

#### Remediation

Use the configured environment:

```go
// Load config first, then init logger
cfg, err := config.Load("")
if err != nil {
    panic("Failed to load config: " + err.Error())
}

if err := logger.Init(cfg.App.Env); err != nil {
    panic("Failed to initialize logger: " + err.Error())
}
```

---

### M-4: Template Rendering Returns Raw Template on Error

**Severity**: MEDIUM  
**CVSS Estimate**: 4.0 (Medium)  
**Location**: `internal/application/services/template_renderer.go:66,79,106,120`

#### Description

When template parsing or execution fails, the raw template string is returned instead of an error, potentially leaking template syntax.

#### Evidence

```go
// template_renderer.go:62-67
if err != nil {
    logger.Warn("Failed to parse template, returning raw string",
        zap.String("template", templateStr),
        zap.Error(err))
    return templateStr, nil  // Returns raw template!
}
```

#### Impact

If a template contains sensitive information or malicious syntax:
- Template syntax is exposed to users
- Could reveal internal logic or data structures
- Potential for template injection if templates are user-controlled

#### Remediation

Return an error instead of the raw template:

```go
if err != nil {
    logger.Error("Failed to parse template",
        zap.String("template", templateStr),
        zap.Error(err))
    return "", fmt.Errorf("template rendering failed: %w", err)
}
```

Or return a safe fallback message:

```go
if err != nil {
    logger.Warn("Failed to parse template, using fallback",
        zap.String("template", templateStr),
        zap.Error(err))
    return "[Template Error]", nil
}
```

---

## LOW Findings

### L-1: Events Without UserID Silently Dropped

**Severity**: LOW  
**Location**: `internal/application/workers/generic_outbox_ingestor.go:424-431`

#### Description

Events without a `userId` field are marked as processed and skipped, potentially causing data loss.

#### Evidence

```go
// generic_outbox_ingestor.go:424-431
if userID == nil {
    logger.Warn("Event has no userId, marking as processed and skipping",
        zap.String("service", s.serviceConfig.Name),
        zap.String("event_id", msg.EventID.String()),
        zap.String("event_type", msg.EventType))
    return nil, fmt.Errorf("SKIP: event has no userId")
}
```

#### Impact

Events that don't have user context (e.g., system events, broadcast events) are silently dropped. This could be intentional, but should be documented and monitored.

#### Remediation

Consider:
- Logging these events at a higher level for monitoring
- Storing them in a separate "unrouted" table for later processing
- Documenting this behavior in API documentation

---

### L-2: DecrementUnreadCount Uses Wrong Redis Key

**Severity**: LOW  
**Location**: `internal/infrastructure/cache/notification_cache.go:136`

#### Description

The `DecrementUnreadCount` method uses a different Redis key prefix than other methods.

#### Evidence

```go
// notification_cache.go:136
func (c *NotificationCache) DecrementUnreadCount(ctx context.Context, userID uuid.UUID) error {
    key := "unread_count:" + userID.String()  // WRONG PREFIX
    return c.client.Decr(ctx, key).Err()
}

// Other methods use:
// key := fmt.Sprintf("user:unread:%s", userID.String())
```

#### Impact

Unread count decrement doesn't work correctly, leading to inconsistent unread counts.

#### Remediation

```go
func (c *NotificationCache) DecrementUnreadCount(ctx context.Context, userID uuid.UUID) error {
    key := fmt.Sprintf("user:unread:%s", userID.String())
    return c.client.Decr(ctx, key).Err()
}
```

---

### L-3: Swagger UI Public in Development Mode

**Severity**: LOW  
**Location**: `internal/api/routes/routes.go:36-48`

#### Description

Swagger UI is completely open in development mode with no authentication.

#### Evidence

```go
// routes.go:36-48
swaggerAuth := func(c *gin.Context) {
    if cfg.App.Env == "production" {
        user, pass, ok := c.Request.BasicAuth()
        if !ok || user != cfg.Swagger.AdminUser || pass != cfg.Swagger.AdminPassword {
            c.Header("WWW-Authenticate", "Basic realm=Restricted")
            c.AbortWithStatus(http.StatusUnauthorized)
            return
        }
    }
    c.Next()
}

engine.GET("/swagger/*any", swaggerAuth, ginSwagger.WrapHandler(swaggerFiles.Handler))
```

#### Impact

In development mode, anyone can access API documentation. This is generally acceptable for development, but should be documented.

#### Remediation

Consider requiring authentication even in development, or document that Swagger is public in dev mode.

---

## Additional Observations

### Positive Security Practices

1. **Parameterized SQL Queries**: All database queries use parameterized statements, preventing SQL injection
2. **User ID Scoping**: All user-specific endpoints properly scope operations to the authenticated user
3. **Admin Role Checks**: Admin endpoints properly check for "admin" or "system" user types
4. **JWT Validation**: JWT tokens are properly validated with issuer, audience, and signature checks
5. **Idempotency**: Event processing uses Redis SetNX for idempotency
6. **Error Handling**: Standardized error responses without leaking internal details
7. **CORS**: Explicit origin allowlisting (though needs review for production)

### Areas Requiring Attention

1. **Event Store Security**: The central event store contains sensitive user data and needs proper access controls
2. **Inter-Service Communication**: API key authentication needs to be mandatory, not optional
3. **WebSocket Security**: Origin validation and token handling need improvement
4. **Input Validation**: Consistent use of validation helpers across all endpoints
5. **Configuration Management**: Remove hardcoded defaults for sensitive values

---

## Remediation Priority

### Immediate (This Week)

1. **C-1**: Add authentication to event query endpoints
2. **C-2**: Add authentication to event ingest endpoint
3. **H-1**: Fix API key auth fail-open behavior
4. **H-2**: Remove hardcoded Swagger password

### Short-term (This Month)

5. **H-3**: Implement WebSocket origin validation
6. **H-4**: Move JWT token from query parameter to more secure method
7. **M-1**: Add input validation to all endpoints
8. **M-3**: Fix logger environment configuration

### Long-term (Next Quarter)

9. **M-2**: Review rate limiter fail-open behavior
10. **M-4**: Fix template error handling
11. **L-1**: Document and monitor unrouted events
12. **L-2**: Fix Redis key inconsistency
13. **L-3**: Review Swagger UI access in all environments

---

## Conclusion

The Notification-Service has a solid foundation with good practices in SQL injection prevention, user scoping, and error handling. However, the **unauthenticated event endpoints** represent a critical security gap that exposes sensitive user data and allows event injection. These must be addressed immediately.

The **API key authentication bypass** and **hardcoded credentials** are also high-priority issues that could lead to unauthorized access in production.

After remediation of the critical and high findings, the service will have a robust security posture suitable for production deployment.

---

**Report Generated**: 2026-11-26  
**Auditor**: AI Security Analysis  
**Next Review**: After remediation of critical findings
