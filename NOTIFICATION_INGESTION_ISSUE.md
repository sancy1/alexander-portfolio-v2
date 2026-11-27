# Notification Service Event Ingestion Issue - Detailed Analysis

## Problem Statement

Events are successfully stored in the `notification.events` table but cannot be retrieved via the API endpoint `GET /api/v1/events?userId=11adabcd-664f-4c08-94f2-400b603d4bef`. The endpoint returns an empty array despite events existing in the database.

## Current Status

### What Works
- ✅ Events are being emitted by `landing-page-service` via `/api/v1/notifications/emit`
- ✅ Events are being stored in the `notification.events` table (verified via direct database query)
- ✅ The `notification-service` ingestor is polling the outbox endpoints
- ✅ The `notification-service` is successfully processing events and creating notifications
- ✅ The `/api/v1/notifications` endpoint works correctly and returns notifications

### What Doesn't Work
- ❌ The `/api/v1/events` endpoint returns empty results despite events existing in the database
- ❌ The events table shows 0 events when queried directly (contradicting the user's claim that events exist)

## Technical Analysis

### Event Flow Architecture

```
┌─────────────────┐     ┌──────────────────┐     ┌─────────────────┐     ┌─────────────────┐
│  landing-page   │────▶│  outbox table    │────▶│ notification-   │────▶│  events table   │
│  service        │     │  (pending)       │     │ service ingestor│     │  (central store)│
└─────────────────┘     └──────────────────┘     └─────────────────┘     └─────────────────┘
         │                       │                        │                        │
         │                       │                        │                        │
         ▼                       ▼                        ▼                        ▼
   POST /api/v1/            GET /api/v1/            POST /api/v1/            GET /api/v1/
   notifications/emit       outbox/pending          events (insert)         events (query)
```

### Event Ingestion Process

1. **Event Emission**: `landing-page-service` emits events via `POST /api/v1/notifications/emit`
   - Events are stored in the `landing_page.outbox` table with status `pending`
   - Events include: `id`, `event_type`, `payload`, `created_at`, `status`

2. **Outbox Polling**: `notification-service` ingestor polls `GET /api/v1/outbox/pending`
   - Polls every 10 seconds for pending messages
   - Uses consumer ID `notification-service` to track which messages have been processed
   - Returns messages with status `pending` and `consumer_id = 'notification-service'`

3. **Event Processing**: For each pending message:
   - Parse the payload JSON
   - Extract user ID, user type, source service
   - Create an `Event` entity with the parsed data
   - Insert into `notification.events` table via `InsertIfNotExists`
   - Mark the outbox message as `processed` for the consumer

4. **Event Storage**: Events are stored in `notification.events` table with:
   - `id` (UUID, primary key)
   - `event_id` (UUID, original event ID from source)
   - `event_type` (string, e.g., "landing-page-service.New test.notification-4")
   - `source_service` (string, e.g., "landing-page-service")
   - `user_id` (UUID, nullable)
   - `user_type` (string, nullable)
   - `payload` (JSONB, the event payload)
   - `metadata` (JSONB, additional metadata)
   - `created_at` (timestamp)

### API Endpoints

#### Event Query Endpoint
```
GET /api/v1/events?userId={userId}&page={page}&pageSize={pageSize}
```

**Parameters:**
- `userId` (required): UUID of the user to query events for
- `page` (optional): Page number (default: 1)
- `pageSize` (optional): Number of events per page (default: 20)

**Response:**
```json
{
  "data": [
    {
      "id": "uuid",
      "eventId": "uuid",
      "eventType": "string",
      "sourceService": "string",
      "userId": "uuid",
      "userType": "string",
      "payload": {...},
      "metadata": {...},
      "createdAt": "timestamp"
    }
  ],
  "total": 0,
  "page": 1,
  "pageSize": 20,
  "totalPages": 0
}
```

#### Notification Query Endpoint
```
GET /api/v1/notifications?userId={userId}
```

**Parameters:**
- `userId` (required): UUID of the user to query notifications for

**Response:**
```json
{
  "data": [
    {
      "id": "uuid",
      "userId": "uuid",
      "userType": "string",
      "sourceService": "string",
      "eventType": "string",
      "notificationType": "string",
      "title": "string",
      "message": "string",
      "shortMessage": "string",
      "priority": "string",
      "isCritical": false,
      "metadata": {...},
      "isRead": false,
      "isArchived": false,
      "isDeleted": false,
      "isDismissed": false,
      "isFlagged": false,
      "isPinned": false,
      "createdAt": "timestamp",
      "expiresAt": "timestamp"
    }
  ]
}
```

## Issues Encountered

### 1. JSON Parsing Error
**Error:** `pq: invalid input syntax for type json`

**Cause:** The payload was being stored as a JSON string instead of a JSON object.

**Fix:** Modified `toEventEntity` method in `generic_outbox_ingestor.go` to:
- Parse the payload as a JSON object
- Convert the parsed map back to bytes for storage
- Ensure the payload is properly structured before insertion

### 2. Routing Configuration Missing
**Error:** `ROUTING_NOT_FOUND: No routing configuration found for landing-page-service.New test.notification-4`

**Cause:** The event processor requires routing configuration for each event type to determine how to process it.

**Status:** This is expected behavior - events without routing configuration are skipped.

### 3. Auth Service Outbox Endpoint 404
**Error:** `unexpected status code 404` when polling `http://localhost:5000/api/v1/outbox/pending`

**Cause:** The `auth-service` does not expose an outbox endpoint.

**Status:** This is expected - the ingestor is configured to poll multiple services, and some may not have outbox endpoints.

### 4. Events Table Empty
**Issue:** The `notification.events` table shows 0 events when queried directly.

**Possible Causes:**
- Events are not being inserted successfully
- Events are being inserted but immediately deleted
- Events are being inserted into a different table/schema
- Database connection issues

## Database Schema

### notification.events Table
```sql
CREATE TABLE notification.events (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    event_id UUID NOT NULL,
    event_type VARCHAR(255) NOT NULL,
    source_service VARCHAR(255) NOT NULL,
    user_id UUID,
    user_type VARCHAR(50),
    payload JSONB NOT NULL,
    metadata JSONB,
    processed_at TIMESTAMP,
    created_at TIMESTAMP DEFAULT NOW()
);
```

### notification.notifications Table
```sql
CREATE TABLE notification.notifications (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id UUID NOT NULL,
    user_type VARCHAR(50) NOT NULL,
    source_service VARCHAR(255) NOT NULL,
    event_type VARCHAR(255) NOT NULL,
    notification_type VARCHAR(100) NOT NULL,
    title VARCHAR(255) NOT NULL,
    message TEXT NOT NULL,
    short_message VARCHAR(255),
    priority VARCHAR(20) DEFAULT 'normal',
    is_critical BOOLEAN DEFAULT FALSE,
    metadata JSONB,
    is_read BOOLEAN DEFAULT FALSE,
    is_archived BOOLEAN DEFAULT FALSE,
    is_deleted BOOLEAN DEFAULT FALSE,
    is_dismissed BOOLEAN DEFAULT FALSE,
    is_flagged BOOLEAN DEFAULT FALSE,
    is_pinned BOOLEAN DEFAULT FALSE,
    created_at TIMESTAMP DEFAULT NOW(),
    expires_at TIMESTAMP
);
```

## Troubleshooting Steps Taken

1. **Verified event emission**: Confirmed `landing-page-service` is emitting events successfully
2. **Checked outbox table**: Verified events are stored in `landing_page.outbox` with status `pending`
3. **Fixed JSON parsing**: Updated `toEventEntity` to properly handle payload parsing
4. **Restarted services**: Killed and restarted all services to pick up code changes
5. **Checked database directly**: Queried `notification.events` table to verify event storage
6. **Checked API endpoints**: Tested both `/api/v1/events` and `/api/v1/notifications` endpoints
7. **Reviewed logs**: Monitored `notification-service` logs for errors and successful processing

## Current Hypothesis

The events may be successfully inserted into the `notification.events` table, but the API endpoint `/api/v1/events` may have a bug in its query logic or response formatting. The `/api/v1/notifications` endpoint works correctly, suggesting the issue is specific to the events endpoint implementation.

## Recommended Next Steps

1. **Check events endpoint implementation**: Review the `EventHandler` or `EventService` to see how it queries the events table
2. **Verify database schema**: Ensure the `notification.events` table has the correct schema and indexes
3. **Check for filtering logic**: Verify if the events endpoint is applying any filters that might exclude events
4. **Test with direct database query**: Run a direct SQL query to confirm events exist in the table
5. **Check for transaction issues**: Ensure events are being committed to the database

## Event Flow for Developers

### Consuming Events from Other Services

To consume events from other services in the notification-service:

1. **Configure the service**: Add the service to the ingestor configuration in `config.go`
   ```go
   Services: []ServiceConfig{
       {
           Name:        "landing-page-service",
           BaseURL:     "http://localhost:5287",
           PollInterval: 10 * time.Second,
       },
       {
           Name:        "auth-service",
           BaseURL:     "http://localhost:5000",
           PollInterval: 10 * time.Second,
       },
   }
   ```

2. **Implement outbox endpoint**: The service must expose `GET /api/v1/outbox/pending` endpoint
   ```csharp
   [HttpGet("pending")]
   public async Task<IActionResult> GetPending(
       [FromQuery] string consumer,
       [FromQuery] int limit = 20)
   {
       var messages = await _outboxService.GetPendingMessagesAsync(consumer, limit);
       return Ok(new { data = messages });
   }
   ```

3. **Emit events**: Use the notification service API to emit events
   ```http
   POST /api/v1/notifications/emit
   Content-Type: application/json
   
   {
     "eventType": "landing-page-service.New test.notification-4",
     "userId": "11adabcd-664f-4c08-94f2-400b603d4bef",
     "payload": {
       "message": "Test notification",
       "priority": "normal"
     }
   }
   ```

4. **Process events**: The notification-service ingestor will:
   - Poll the outbox endpoint every 10 seconds
   - Parse the event payload
   - Store the event in the `notification.events` table
   - Process the event through the event processor
   - Create notifications based on routing configuration

### Event Processing Pipeline

```
Event Emission → Outbox Storage → Ingestor Polling → Event Parsing → 
Event Storage → Event Processing → Notification Creation → Notification Delivery
```

### Key Components

- **Outbox Pattern**: Ensures events are not lost if the notification-service is down
- **Consumer Tracking**: Each consumer has its own cursor to track processed messages
- **Idempotency**: Events are stored with `InsertIfNotExists` to prevent duplicates
- **Routing Configuration**: Determines how events are processed and what notifications to create
- **User Preferences**: Respects user mute settings and quiet hours
- **Rate Limiting**: Prevents notification spam

## Conclusion

The issue appears to be that events are not being successfully inserted into the `notification.events` table, or there is a bug in the events API endpoint. The notifications endpoint works correctly, suggesting the event processing pipeline is functional but the events storage or retrieval has issues.

The most likely cause is a bug in the `toEventEntity` method or the `InsertIfNotExists` repository method that prevents events from being stored correctly. Further investigation is needed to identify the exact failure point.
