# Microservices Handover Documentation

**Date:** November 25, 2026  
**Status:** In Progress - Critical Issues Identified  
**Author:** Cascade AI Assistant

---

## 1. SUMMARY AND OVERVIEW OF THE THREE SERVICES

### 1.1 Auth-Service
**Purpose:** User authentication and authorization service  
**Technology:** .NET 9/10, ASP.NET Core, PostgreSQL, Redis  
**Port:** 8080 (default)  
**Key Responsibilities:**
- User registration and login
- JWT token generation and validation
- Password hashing and verification
- User profile management
- Role-based access control (RBAC)
- Session management

**Database Schema:**
- `auth.users` - User accounts
- `auth.refresh_tokens` - JWT refresh tokens
- `auth.roles` - User roles
- `auth.user_roles` - User-role mappings

**Key Endpoints:**
- `POST /api/auth/register` - User registration
- `POST /api/auth/login` - User login
- `POST /api/auth/refresh` - Token refresh
- `GET /api/auth/profile` - Get user profile
- `PUT /api/auth/profile` - Update user profile

---

### 1.2 Landing-Page-Service
**Purpose:** Landing page content management and media handling  
**Technology:** .NET 10, ASP.NET Core, PostgreSQL, Redis, ImageKit  
**Port:** 5287  
**Key Responsibilities:**
- Landing page content CRUD operations
- Media upload and management (via ImageKit)
- Content versioning
- SEO metadata management
- Draft/publish workflow
- Event emission to notification-service

**Database Schema:**
- `landing.pages` - Landing page content
- `landing.media` - Media assets metadata
- `landing.content_versions` - Content version history
- `landing.outbox_messages` - Outbox pattern for event emission
- `landing.inbox_messages` - Inbox pattern for event consumption

**Key Endpoints:**
- `GET /api/pages` - List landing pages
- `POST /api/pages` - Create landing page
- `PUT /api/pages/{id}` - Update landing page
- `DELETE /api/pages/{id}` - Delete landing page
- `POST /api/media/upload` - Upload media
- `POST /api/admin/test/emit-notification` - Test notification emission

---

### 1.3 Notification-Service
**Purpose:** Centralized notification and event processing service  
**Technology:** Go 1.21+, Gin framework, PostgreSQL, sqlx  
**Port:** 8081  
**Key Responsibilities:**
- Event ingestion from other services
- Event routing and processing
- Notification creation and delivery
- Outbox pattern for reliable event publishing
- Inbox pattern for reliable event consumption
- Central event store for all system events

**Database Schema:**
- `notification.events` - Central event store
- `notification.inbox_messages` - Inbox pattern for event consumption
- `notification.outbox_messages` - Outbox pattern for event publishing
- `notification.outbox_message_consumers` - Consumer tracking for outbox
- `notification.event_routing_config` - Event routing configuration
- `notification.notifications` - User notifications
- `notification.notification_preferences` - User notification preferences

**Key Endpoints:**
- `GET /api/v1/events` - Get events (currently returning internal_error)
- `GET /api/v1/outbox/pending` - Get pending outbox messages for consumer
- `POST /api/v1/outbox/acknowledge` - Acknowledge outbox message processing
- `GET /api/v1/notifications` - Get user notifications
- `POST /api/v1/notifications` - Create notification

---

## 2. HOW THEY INTERACT WITH EACH OTHER

### 2.1 Service Communication Architecture

The services communicate using an **event-driven architecture** with the **outbox pattern** and **inbox pattern** for reliable message delivery.

```
┌─────────────────┐
│  Auth-Service   │
│   (Port 8080)   │
└────────┬────────┘
         │
         │ Events (User registered, logged in, etc.)
         │
         ▼
┌─────────────────┐
│ Landing-Page-   │
│   Service       │
│   (Port 5287)   │
└────────┬────────┘
         │
         │ Events (Content updated, media uploaded, etc.)
         │
         ▼
┌─────────────────┐
│ Notification-   │
│   Service       │
│   (Port 8081)   │
└─────────────────┘
         │
         │ Notifications
         │
         ▼
    End Users
```

### 2.2 Event Flow

1. **Auth-Service** emits events when:
   - User registers
   - User logs in
   - User profile is updated
   - Password is changed

2. **Landing-Page-Service** emits events when:
   - Landing page content is created/updated/deleted
   - Media is uploaded
   - Content is published/unpublished
   - Test notifications are triggered

3. **Notification-Service** consumes events and:
   - Stores events in central event store
   - Routes events based on configuration
   - Creates notifications for users
   - Delivers notifications via configured channels

### 2.3 Current Interaction Status

**⚠️ CRITICAL ISSUE:** The event flow is currently **NOT WORKING** due to:
- Database connection issues (Neon pooler endpoint)
- Missing routing configurations
- Service connectivity problems

---

## 3. EVENT ARCHITECTURE, FLOW, AND FUTURE CONNECTIONS

### 3.1 Intended Architecture (Without Kafka/RabbitMQ)

The system was designed to use a **database-backed event bus** pattern instead of traditional message brokers like Kafka or RabbitMQ. This approach provides:

- **Simplicity:** No additional infrastructure to manage
- **Reliability:** Database transactions ensure atomicity
- **Debugging:** Events are queryable in the database
- **Cost:** No additional service costs

### 3.2 Outbox Pattern Implementation

**How it works:**

1. **Event Emission:**
   - Service performs business operation
   - Service writes event to `outbox_messages` table in same transaction
   - Service commits transaction

2. **Event Publishing:**
   - Background worker polls `outbox_messages` table
   - Worker publishes events to target service
   - Worker marks messages as published

3. **Event Consumption:**
   - Target service receives event
   - Target service writes to `inbox_messages` table
   - Target service processes event
   - Target service marks message as processed

### 3.3 Inbox Pattern Implementation

**How it works:**

1. **Event Reception:**
   - Service receives event from another service
   - Service writes to `inbox_messages` table
   - Service processes event idempotently

2. **Duplicate Prevention:**
   - Unique constraint on `event_id`
   - Service checks if event already processed
   - Service skips duplicate events

### 3.4 Event Routing Configuration

Events are routed based on configuration in `notification.event_routing_config`:

```sql
CREATE TABLE notification.event_routing_config (
    id integer PRIMARY KEY,
    source_service varchar(100) NOT NULL,
    event_type varchar(200) NOT NULL,
    event_version varchar(20) DEFAULT '1.0' NOT NULL,
    notification_type varchar(100) NOT NULL,
    priority varchar(20) DEFAULT 'normal' NOT NULL,
    title_template text NOT NULL,
    message_template text NOT NULL,
    is_active boolean DEFAULT true NOT NULL,
    created_at timestamp DEFAULT NOW() NOT NULL,
    updated_at timestamp DEFAULT NOW() NOT NULL
);
```

**Example Configuration:**
```sql
INSERT INTO notification.event_routing_config (
    source_service, event_type, notification_type, 
    title_template, message_template, priority
) VALUES (
    'landing-page-service',
    'landing.test.notification',
    'test_notification',
    'Test Notification',
    'Test notification from {{source_service}}: {{message}}',
    'normal'
);
```

### 3.5 Future Service Integration

To add a new service (e.g., `blog-service`):

1. **Create Outbox Table:**
   ```sql
   CREATE TABLE blog.outbox_messages (
       id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
       event_type VARCHAR(200) NOT NULL,
       event_id UUID NOT NULL,
       payload JSONB NOT NULL,
       status VARCHAR(20) DEFAULT 'pending',
       created_at TIMESTAMP DEFAULT NOW(),
       published_at TIMESTAMP
   );
   ```

2. **Create Inbox Table:**
   ```sql
   CREATE TABLE blog.inbox_messages (
       id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
       event_id UUID NOT NULL UNIQUE,
       event_type VARCHAR(200) NOT NULL,
       payload JSONB NOT NULL,
       processed BOOLEAN DEFAULT false,
       received_at TIMESTAMP DEFAULT NOW(),
       processed_at TIMESTAMP
   );
   ```

3. **Add Routing Configuration:**
   ```sql
   INSERT INTO notification.event_routing_config (
       source_service, event_type, notification_type,
       title_template, message_template
   ) VALUES (
       'blog-service',
       'blog.post.published',
       'blog_notification',
       'New Blog Post',
       'A new blog post has been published: {{title}}'
   );
   ```

4. **Implement Event Emitter:**
   - Add outbox emitter to blog-service
   - Emit events on business operations

5. **Implement Event Consumer:**
   - Add inbox processor to blog-service
   - Process events from notification-service

---

## 4. WHAT IS WORKING AT THE MOMENT

### 4.1 Notification-Service

**✅ Working:**
- Service starts successfully
- HTTP server responds on port 8081
- API endpoints are accessible
- Database connection established (after DSN fix)
- Basic CRUD operations work
- Outbox polling endpoint responds

**❌ Not Working:**
- Event ingestion from landing-page-service
- Event routing and processing
- `/api/v1/events` endpoint returns `internal_error`
- Prepared statement errors (intermittent)
- Context cancellation errors in outbox queries

### 4.2 Landing-Page-Service

**✅ Working:**
- Service starts successfully
- HTTP server responds on port 5287
- Database connection established
- Basic CRUD operations work
- Media upload functionality
- Outbox message creation

**❌ Not Working:**
- Connection to notification-service (localhost:8081)
- Event emission to notification-service
- Database connection issues (Neon pooler)
- AuthInboxPollerJob failures

### 4.3 Auth-Service

**✅ Working:**
- Service starts successfully
- User authentication works
- JWT token generation works
- Basic user management

**❌ Not Working:**
- Event emission to notification-service (not implemented)
- Integration with notification system

---

## 5. CHALLENGES YOU ARE FACING AND YET TO RESOLVE

### 5.1 Critical Issues

1. **Database Connection Issues (Neon Pooler)**
   - Both services experiencing connection failures
   - Prepared statement errors
   - Context cancellation errors
   - Intermittent connectivity

2. **Service Connectivity**
   - Landing-page-service cannot connect to notification-service
   - Circuit breaker open due to previous failures
   - Connection refused errors

3. **Event Processing Failures**
   - Events not being ingested
   - Routing configurations missing
   - Processing errors

4. **API Endpoint Failures**
   - `/api/v1/events` returns `internal_error`
   - Outbox queries failing
   - Database query errors

### 5.2 Technical Debt

1. **Missing Routing Configurations**
   - No routing configs for landing-page-service events
   - Need to add configs for all event types

2. **Error Handling**
   - Poor error messages
   - Insufficient logging
   - Missing retry logic

3. **Monitoring**
   - No health checks
   - No metrics
   - No alerting

---

## 6. DETAILED EXPLANATION OF THE CHALLENGES

### 6.1 Database Connection Issues

**Root Cause:** Neon database pooler endpoint causing protocol mismatches

**Symptoms:**
```
pq: bind message has 8 result formats but query has 12 columns
pq: bind message supplies 3 parameters, but prepared statement requires 2
Npgsql.NpgsqlException (0x80004005): No such host is known
```

**Technical Details:**
- Neon pooler endpoint: `ep-fragrant-bread-aqz5rywh-pooler.c-8.us-east-1.aws.neon.tech`
- Direct endpoint: `ep-fragrant-bread-aqz5rywh.c-8.us-east-1.aws.neon.tech`
- Pooler causes prepared statement caching issues
- lib/pq driver incompatible with pooler protocol

**Impact:**
- Intermittent connection failures
- Query execution errors
- Service instability
- Event processing failures

**Solution Applied:**
- Updated notification-service DSN to use direct endpoint
- Removed `-pooler` from hostname
- Added `search_path=notification` parameter

**Remaining Issues:**
- Landing-page-service still using pooler endpoint
- Need to update landing-page-service database configuration

### 6.2 Service Connectivity Issues

**Root Cause:** Notification-service not running or inaccessible

**Symptoms:**
```
System.Net.Http.HttpRequestException: No connection could be made because the target machine actively refused it. (localhost:8081)
Portfolio.Resilience.Errors.ResilienceException: Circuit open for policy 'notification-outbox'
```

**Technical Details:**
- Landing-page-service configured to connect to `localhost:8081`
- Notification-service may not be running
- Circuit breaker opened due to previous failures
- Resilience policy preventing reconnection attempts

**Impact:**
- Events cannot be emitted
- Notifications not created
- Service integration broken

**Solution Needed:**
1. Ensure notification-service is running
2. Check port 8081 is accessible
3. Reset circuit breaker
4. Verify API key configuration

### 6.3 Event Processing Failures

**Root Cause:** Missing routing configurations and database issues

**Symptoms:**
```
ROUTING_NOT_FOUND
Failed to get pending messages for consumer
context canceled
```

**Technical Details:**
- No routing configs for landing-page-service events
- Database queries failing due to connection issues
- Context cancellation in long-running queries
- Prepared statement mismatches

**Impact:**
- Events not processed
- Notifications not created
- Users not notified

**Solution Applied:**
- Added routing configurations for landing-page-service events
- Created `add_routing_config` script
- Configured event types: `test.notification`, `landing.test.notification`, `content.updated`, `media.uploaded`

**Remaining Issues:**
- Database connection still unstable
- Context cancellation errors persist
- Need to optimize queries

### 6.4 API Endpoint Failures

**Root Cause:** Database connection and query issues

**Symptoms:**
```
GET /api/v1/events returns internal_error
GET /api/v1/outbox/pending returns 500
```

**Technical Details:**
- Database queries timing out
- Prepared statement errors
- Context cancellation
- Connection pool exhaustion

**Impact:**
- API unusable
- Frontend cannot fetch data
- Event processing blocked

**Solution Needed:**
1. Fix database connection issues
2. Optimize queries
3. Add connection pooling
4. Implement query timeouts
5. Add retry logic

---

## 7. SCHEMA DATABASE STRUCTURE AND IMPORTANT DATA

### 7.1 Notification-Service Schema

#### 7.1.1 Central Event Store
```sql
CREATE TABLE notification.events (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    event_id UUID NOT NULL UNIQUE,
    event_type VARCHAR(200) NOT NULL,
    source_service VARCHAR(100) NOT NULL,
    correlation_id UUID,
    causation_id UUID,
    payload JSONB NOT NULL,
    headers JSONB,
    created_at TIMESTAMP DEFAULT NOW() NOT NULL,
    processed_at TIMESTAMP,
    status VARCHAR(20) DEFAULT 'pending' NOT NULL
);

CREATE INDEX idx_events_event_id ON notification.events(event_id);
CREATE INDEX idx_events_event_type ON notification.events(event_type);
CREATE INDEX idx_events_source_service ON notification.events(source_service);
CREATE INDEX idx_events_created_at ON notification.events(created_at);
CREATE INDEX idx_events_status ON notification.events(status);
```

#### 7.1.2 Inbox Messages
```sql
CREATE TABLE notification.inbox_messages (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    event_id UUID NOT NULL UNIQUE,
    event_type VARCHAR(200) NOT NULL,
    routing_key VARCHAR(200),
    payload JSONB NOT NULL,
    received_at TIMESTAMP DEFAULT NOW() NOT NULL,
    processed BOOLEAN DEFAULT false NOT NULL,
    created_at TIMESTAMP DEFAULT NOW() NOT NULL
);

CREATE INDEX idx_inbox_event_id ON notification.inbox_messages(event_id);
CREATE INDEX idx_inbox_processed ON notification.inbox_messages(processed);
CREATE INDEX idx_inbox_received_at ON notification.inbox_messages(received_at);
```

#### 7.1.3 Outbox Messages
```sql
CREATE TABLE notification.outbox_messages (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    event_type VARCHAR(200) NOT NULL,
    event_id UUID NOT NULL,
    correlation_id UUID,
    causation_id UUID,
    routing_key VARCHAR(200),
    broker VARCHAR(50) DEFAULT 'internal' NOT NULL,
    payload JSONB NOT NULL,
    payload_size_bytes INTEGER,
    status VARCHAR(20) DEFAULT 'pending' NOT NULL,
    processed_at TIMESTAMP,
    published_at TIMESTAMP,
    retry_count INTEGER DEFAULT 0 NOT NULL,
    max_retries INTEGER DEFAULT 3 NOT NULL,
    next_retry_at TIMESTAMP,
    last_error TEXT,
    error_details JSONB,
    partition_key VARCHAR(100),
    headers JSONB,
    delivery_guarantee VARCHAR(20) DEFAULT 'at_least_once' NOT NULL,
    is_relay BOOLEAN DEFAULT false NOT NULL,
    created_at TIMESTAMP DEFAULT NOW() NOT NULL,
    updated_at TIMESTAMP DEFAULT NOW() NOT NULL
);

CREATE INDEX idx_outbox_status ON notification.outbox_messages(status);
CREATE INDEX idx_outbox_event_type ON notification.outbox_messages(event_type);
CREATE INDEX idx_outbox_created_at ON notification.outbox_messages(created_at);
CREATE INDEX idx_outbox_next_retry ON notification.outbox_messages(next_retry_at);
```

#### 7.1.4 Outbox Message Consumers
```sql
CREATE TABLE notification.outbox_message_consumers (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    outbox_message_id UUID NOT NULL REFERENCES notification.outbox_messages(id) ON DELETE CASCADE,
    consumer_id VARCHAR(100) NOT NULL,
    processed_at TIMESTAMP,
    created_at TIMESTAMP DEFAULT NOW() NOT NULL,
    UNIQUE(outbox_message_id, consumer_id)
);

CREATE INDEX idx_consumers_outbox_message ON notification.outbox_message_consumers(outbox_message_id);
CREATE INDEX idx_consumers_consumer_id ON notification.outbox_message_consumers(consumer_id);
CREATE INDEX idx_consumers_processed ON notification.outbox_message_consumers(processed_at);
```

#### 7.1.5 Event Routing Configuration
```sql
CREATE TABLE notification.event_routing_config (
    id SERIAL PRIMARY KEY,
    source_service VARCHAR(100) NOT NULL,
    event_type VARCHAR(200) NOT NULL,
    event_version VARCHAR(20) DEFAULT '1.0' NOT NULL,
    notification_type VARCHAR(100) NOT NULL,
    priority VARCHAR(20) DEFAULT 'normal' NOT NULL,
    title_template TEXT NOT NULL,
    message_template TEXT NOT NULL,
    is_active BOOLEAN DEFAULT true NOT NULL,
    created_at TIMESTAMP DEFAULT NOW() NOT NULL,
    updated_at TIMESTAMP DEFAULT NOW() NOT NULL,
    UNIQUE(source_service, event_type, event_version)
);

CREATE INDEX idx_routing_source_service ON notification.event_routing_config(source_service);
CREATE INDEX idx_routing_event_type ON notification.event_routing_config(event_type);
CREATE INDEX idx_routing_active ON notification.event_routing_config(is_active);
```

#### 7.1.6 Notifications
```sql
CREATE TABLE notification.notifications (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id UUID NOT NULL,
    notification_type VARCHAR(100) NOT NULL,
    title VARCHAR(200) NOT NULL,
    message TEXT NOT NULL,
    priority VARCHAR(20) DEFAULT 'normal' NOT NULL,
    is_read BOOLEAN DEFAULT false NOT NULL,
    read_at TIMESTAMP,
    action_url VARCHAR(500),
    action_text VARCHAR(100),
    metadata JSONB,
    created_at TIMESTAMP DEFAULT NOW() NOT NULL,
    expires_at TIMESTAMP
);

CREATE INDEX idx_notifications_user_id ON notification.notifications(user_id);
CREATE INDEX idx_notifications_is_read ON notification.notifications(is_read);
CREATE INDEX idx_notifications_created_at ON notification.notifications(created_at);
CREATE INDEX idx_notifications_expires_at ON notification.notifications(expires_at);
```

### 7.2 Landing-Page-Service Schema

#### 7.2.1 Landing Pages
```sql
CREATE TABLE landing.pages (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    title VARCHAR(200) NOT NULL,
    slug VARCHAR(200) UNIQUE NOT NULL,
    content JSONB NOT NULL,
    status VARCHAR(20) DEFAULT 'draft' NOT NULL,
    meta_title VARCHAR(200),
    meta_description TEXT,
    meta_keywords VARCHAR(500),
    og_image_url VARCHAR(500),
    created_at TIMESTAMP DEFAULT NOW() NOT NULL,
    updated_at TIMESTAMP DEFAULT NOW() NOT NULL,
    published_at TIMESTAMP,
    created_by UUID NOT NULL
);

CREATE INDEX idx_pages_slug ON landing.pages(slug);
CREATE INDEX idx_pages_status ON landing.pages(status);
CREATE INDEX idx_pages_created_at ON landing.pages(created_at);
```

#### 7.2.2 Media Assets
```sql
CREATE TABLE landing.media (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    filename VARCHAR(255) NOT NULL,
    original_filename VARCHAR(255) NOT NULL,
    mime_type VARCHAR(100) NOT NULL,
    file_size INTEGER NOT NULL,
    url VARCHAR(500) NOT NULL,
    thumbnail_url VARCHAR(500),
    width INTEGER,
    height INTEGER,
    alt_text VARCHAR(200),
    uploaded_by UUID NOT NULL,
    created_at TIMESTAMP DEFAULT NOW() NOT NULL
);

CREATE INDEX idx_media_uploaded_by ON landing.media(uploaded_by);
CREATE INDEX idx_media_created_at ON landing.media(created_at);
```

#### 7.2.3 Outbox Messages
```sql
CREATE TABLE landing.outbox_messages (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    event_type VARCHAR(200) NOT NULL,
    event_id UUID NOT NULL,
    correlation_id UUID,
    causation_id UUID,
    routing_key VARCHAR(200),
    broker VARCHAR(50) DEFAULT 'internal' NOT NULL,
    payload JSONB NOT NULL,
    payload_size_bytes INTEGER,
    status VARCHAR(20) DEFAULT 'pending' NOT NULL,
    processed_at TIMESTAMP,
    published_at TIMESTAMP,
    retry_count INTEGER DEFAULT 0 NOT NULL,
    max_retries INTEGER DEFAULT 3 NOT NULL,
    next_retry_at TIMESTAMP,
    last_error TEXT,
    error_details JSONB,
    partition_key VARCHAR(100),
    headers JSONB,
    delivery_guarantee VARCHAR(20) DEFAULT 'at_least_once' NOT NULL,
    is_relay BOOLEAN DEFAULT false NOT NULL,
    created_at TIMESTAMP DEFAULT NOW() NOT NULL,
    updated_at TIMESTAMP DEFAULT NOW() NOT NULL
);

CREATE INDEX idx_outbox_status ON landing.outbox_messages(status);
CREATE INDEX idx_outbox_event_type ON landing.outbox_messages(event_type);
CREATE INDEX idx_outbox_created_at ON landing.outbox_messages(created_at);
```

### 7.3 Auth-Service Schema

#### 7.3.1 Users
```sql
CREATE TABLE auth.users (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    email VARCHAR(255) UNIQUE NOT NULL,
    password_hash VARCHAR(255) NOT NULL,
    first_name VARCHAR(100) NOT NULL,
    last_name VARCHAR(100) NOT NULL,
    is_active BOOLEAN DEFAULT true NOT NULL,
    email_verified BOOLEAN DEFAULT false NOT NULL,
    created_at TIMESTAMP DEFAULT NOW() NOT NULL,
    updated_at TIMESTAMP DEFAULT NOW() NOT NULL,
    last_login_at TIMESTAMP
);

CREATE INDEX idx_users_email ON auth.users(email);
CREATE INDEX idx_users_is_active ON auth.users(is_active);
```

#### 7.3.2 Refresh Tokens
```sql
CREATE TABLE auth.refresh_tokens (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id UUID NOT NULL REFERENCES auth.users(id) ON DELETE CASCADE,
    token_hash VARCHAR(255) NOT NULL,
    expires_at TIMESTAMP NOT NULL,
    created_at TIMESTAMP DEFAULT NOW() NOT NULL,
    revoked_at TIMESTAMP,
    replaced_by_token_id UUID
);

CREATE INDEX idx_refresh_tokens_user_id ON auth.refresh_tokens(user_id);
CREATE INDEX idx_refresh_tokens_token_hash ON auth.refresh_tokens(token_hash);
CREATE INDEX idx_refresh_tokens_expires_at ON auth.refresh_tokens(expires_at);
```

---

## 8. ADDITIONAL USEFUL INFORMATION

### 8.1 Environment Variables

#### Notification-Service (.env)
```env
DATABASE_URL=postgresql://user:password@host:5432/database?sslmode=require&search_path=notification
PORT=8081
API_KEY=<INTER_SERVICE_API_KEY>
LOG_LEVEL=info
```

#### Landing-Page-Service (.env)
```env
DATABASE_URL=postgresql://user:password@host:5432/database?sslmode=require
NOTIFICATION_SERVICE_URL=http://localhost:8081
PORT=5287
REDIS_URL=redis://localhost:6379
IMAGEKIT_PUBLIC_KEY=your-public-key
IMAGEKIT_PRIVATE_KEY=your-private-key
IMAGEKIT_URL_ENDPOINT=https://ik.imagekit.io/your-imagekit-id
JWT_KEY=your-jwt-secret-key
JWT_ISSUER=auth-service
JWT_AUDIENCE=portfolio-api
```

#### Auth-Service (.env)
```env
DATABASE_URL=postgresql://user:password@host:5432/database?sslmode=require
PORT=8080
REDIS_URL=redis://localhost:6379
JWT_KEY=your-jwt-secret-key
JWT_ISSUER=auth-service
JWT_AUDIENCE=portfolio-api
JWT_EXPIRATION_MINUTES=60
```

### 8.2 Database Connection Strings

**Neon Database (Current):**
- Pooler: `ep-fragrant-bread-aqz5rywh-pooler.c-8.us-east-1.aws.neon.tech`
- Direct: `ep-fragrant-bread-aqz5rywh.c-8.us-east-1.aws.neon.tech`
- Database: `neondb`
- User: `neondb_owner`
- Password: **REDACTED — rotate in Neon console; never commit credentials. Retrieve from your secret manager / `.env` files.**

**Recommended DSN Format:**
```
postgresql://neondb_owner:<DB_PASSWORD>@ep-fragrant-bread-aqz5rywh.c-8.us-east-1.aws.neon.tech/neondb?sslmode=require&search_path=notification
```

### 8.3 API Keys and Secrets

**Inter-Service API Key:**
```
<INTER_SERVICE_API_KEY — stored in .env / secret manager only>
```

**JWT Secret:**
```
<JWT_SECRET — stored in .env / secret manager only; rotate if previously committed>
```

### 8.4 Testing Commands

#### Test Notification-Service Health
```bash
curl http://localhost:8081/health
```

#### Test Outbox Endpoint
```bash
curl -H "X-API-Key: <INTER_SERVICE_API_KEY>" \
     "http://localhost:8081/api/v1/outbox/pending?consumer_id=landing-page-service&limit=10"
```

#### Test Landing-Page-Service
```bash
curl http://localhost:5287/health
```

#### Test Auth-Service
```bash
curl http://localhost:8080/health
```

### 8.5 Debugging Scripts

#### Check Database Connection
```go
// cmd/check_dsn/main.go
package main

import (
    "database/sql"
    "fmt"
    "os"
    _ "github.com/lib/pq"
)

func main() {
    dsn := os.Getenv("DATABASE_URL")
    db, err := sql.Open("postgres", dsn)
    if err != nil {
        fmt.Println("Error:", err)
        return
    }
    defer db.Close()
    
    err = db.Ping()
    if err != nil {
        fmt.Println("Ping failed:", err)
        return
    }
    fmt.Println("Database connection successful")
}
```

#### Check Routing Configuration
```go
// cmd/check_routing/main.go
package main

import (
    "database/sql"
    "fmt"
    "os"
    _ "github.com/lib/pq"
)

func main() {
    dsn := os.Getenv("DATABASE_URL")
    db, err := sql.Open("postgres", dsn)
    if err != nil {
        fmt.Println("Error:", err)
        return
    }
    defer db.Close()
    
    rows, err := db.Query(`
        SELECT source_service, event_type, notification_type, is_active
        FROM notification.event_routing_config
        ORDER BY source_service, event_type
    `)
    if err != nil {
        fmt.Println("Query failed:", err)
        return
    }
    defer rows.Close()
    
    for rows.Next() {
        var source, eventType, notifType string
        var isActive bool
        rows.Scan(&source, &eventType, &notifType, &isActive)
        fmt.Printf("%s | %s | %s | %v\n", source, eventType, notifType, isActive)
    }
}
```

### 8.6 Common Issues and Solutions

#### Issue: "No such host is known"
**Cause:** DNS resolution failure for database host  
**Solution:** Check database hostname, verify network connectivity, use direct endpoint instead of pooler

#### Issue: "Connection refused"
**Cause:** Service not running or port blocked  
**Solution:** Check if service is running, verify port is accessible, check firewall rules

#### Issue: "Prepared statement requires X parameters"
**Cause:** Database driver caching issue with pooler  
**Solution:** Use direct database endpoint, disable prepared statement caching

#### Issue: "Context canceled"
**Cause:** Query timeout or connection pool exhaustion  
**Solution:** Increase timeout, optimize queries, check connection pool settings

### 8.7 Performance Considerations

1. **Database Connection Pooling:**
   - Notification-service: Max 10 connections, Min 2
   - Landing-Page-Service: Max 10 connections, Min 2
   - Auth-Service: Max 10 connections, Min 2

2. **Query Optimization:**
   - Use indexes on frequently queried columns
   - Avoid SELECT * queries
   - Use pagination for large result sets
   - Implement query timeouts

3. **Caching Strategy:**
   - Redis for session data
   - Redis for frequently accessed data
   - Cache invalidation on updates

### 8.8 Security Considerations

1. **API Key Authentication:**
   - All inter-service calls require API key
   - API key stored in environment variables
   - Rotate keys regularly

2. **JWT Token Security:**
   - Short expiration times (60 minutes)
   - Refresh token rotation
   - Secure token storage

3. **Database Security:**
   - SSL/TLS encryption
   - Parameterized queries
   - Principle of least privilege

4. **Input Validation:**
   - Validate all user inputs
   - Sanitize data before storage
   - Use prepared statements

### 8.9 Monitoring and Logging

1. **Structured Logging:**
   - Use structured log format (JSON)
   - Include correlation IDs
   - Log all errors with stack traces

2. **Health Checks:**
   - Implement `/health` endpoints
   - Check database connectivity
   - Check Redis connectivity
   - Check external service connectivity

3. **Metrics:**
   - Request/response times
   - Error rates
   - Database query performance
   - Cache hit rates

### 8.10 Deployment Considerations

1. **Environment Configuration:**
   - Use environment variables for secrets
   - Use configuration files for non-sensitive data
   - Support multiple environments (dev, staging, prod)

2. **Database Migrations:**
   - Use migration tools (e.g., golang-migrate, EF Core Migrations)
   - Version control migration scripts
   - Test migrations before deployment

3. **Service Discovery:**
   - Use service names instead of IP addresses
   - Implement health checks for load balancers
   - Support graceful shutdown

### 8.11 Troubleshooting Checklist

When issues occur, check:

1. **Service Status:**
   - [ ] Is the service running?
   - [ ] Is the port accessible?
   - [ ] Are there any error logs?

2. **Database Connectivity:**
   - [ ] Can you connect to the database?
   - [ ] Are credentials correct?
   - [ ] Is the connection string correct?
   - [ ] Are you using the right endpoint (pooler vs direct)?

3. **Network Connectivity:**
   - [ ] Can services reach each other?
   - [ ] Are firewall rules correct?
   - [ ] Is DNS resolving correctly?

4. **Configuration:**
   - [ ] Are environment variables set?
   - [ ] Are API keys correct?
   - [ ] Are URLs correct?

5. **Dependencies:**
   - [ ] Is Redis running?
   - [ ] Are external services accessible?
   - [ ] Are all required packages installed?

### 8.12 Next Steps for Developer

1. **Immediate Actions:**
   - [ ] Fix landing-page-service database connection (use direct endpoint)
   - [ ] Ensure notification-service is running
   - [ ] Test service connectivity
   - [ ] Verify routing configurations

2. **Short-term Fixes:**
   - [ ] Add health check endpoints
   - [ ] Improve error handling
   - [ ] Add retry logic
   - [ ] Optimize database queries

3. **Long-term Improvements:**
   - [ ] Implement proper monitoring
   - [ ] Add metrics collection
   - [ ] Implement circuit breaker patterns
   - [ ] Add distributed tracing
   - [ ] Consider message broker (Kafka/RabbitMQ) for better scalability

4. **Testing:**
   - [ ] Write integration tests
   - [ ] Test failure scenarios
   - [ ] Load test the system
   - [ ] Test disaster recovery

---

## CONCLUSION

This microservices architecture provides a solid foundation for a scalable, event-driven system. However, critical issues with database connectivity and service communication must be resolved before the system can function properly.

The most pressing issues are:
1. Database connection problems (Neon pooler)
2. Service connectivity failures
3. Missing routing configurations
4. Event processing errors

Once these issues are resolved, the system will be able to:
- Reliably process events between services
- Create and deliver notifications
- Scale to handle more services
- Maintain data consistency
- Provide better user experience

**Recommended Priority:**
1. Fix database connections (HIGH)
2. Restore service connectivity (HIGH)
3. Verify event processing (HIGH)
4. Add monitoring and alerting (MEDIUM)
5. Implement proper testing (MEDIUM)
6. Consider architectural improvements (LOW)

---

**Document Version:** 1.0  
**Last Updated:** November 25, 2026  
**Next Review:** December 25, 2026
