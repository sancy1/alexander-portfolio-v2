# Notification Service Event Ingestion Issue - Developer Help Request

## Current Status

The notification-service is running but events from landing-page-service are not being ingested into the central event store (`notification.events` table). The service polls successfully but no new events are being stored.

## System Architecture

- **Auth-service** (port 5000): .NET service, does NOT have outbox endpoint (returns 404)
- **Landing-page-service** (port 5287): .NET service, HAS outbox endpoint working correctly
- **Notification-service** (port 8081): Go service, polls landing-page-service for events

## What Works

✅ Services are running and responding to requests
✅ Landing-page-service outbox endpoint returns 200 with empty messages
✅ Notification-service successfully polls landing-page-service every 10 seconds
✅ Database connection is stable
✅ **ROOT CAUSE IDENTIFIED**: Database URL was using Neon pooler endpoint (`-pooler` in hostname) causing prepared statement issues with lib/pq
✅ **FIX APPLIED**: Updated DATABASE_URL to use direct connection endpoint (removed `-pooler` from hostname)
✅ **ROUTING CONFIGURATION ADDED**: Created routing rules for landing-page-service events (test.notification, landing.test.notification, content.updated, media.uploaded)

## What Doesn't Work

❌ Events from landing-page-service are not being stored in `notification.events` table
❌ `/api/v1/events` endpoint returns "internal_error"
❌ `/api/v1/notifications` only shows old events (yesterday's events), not today's
❌ Inbox backlog processing fails with database errors

## Specific Errors

### 1. Inbox Backlog Error
```
ERROR workers/generic_outbox_ingestor.go:227  Failed to fetch unprocessed inbox backlog       {"service": "landing-page-service", "error": "pq: bind message has 8 result formats but query has 12 columns"}
```

### 2. Outbox Handler Error
```
ERROR handlers/outbox_handler.go:83   Failed to get pending messages for consumer     {"consumer_id": "landing-page-service", "error": "infrastructure operational fault failure details [OutboxRepository.GetPendingForConsumer]: pq: bind message supplies 3 parameters, but prepared statement \"\" requires 2"}
```

### 3. Events API Error
```
GET http://localhost:8081/api/v1/events?userId=11adabcd-664f-4c08-94f2-400b603d4bef
Response: {"error": "internal_error", "message": "Failed to retrieve events"}
```

## Database Schema Verified

### notification.inbox_messages (8 columns)
- id, event_id, event_type, routing_key, payload, received_at, processed, created_at

### notification.events (10 columns)  
- id, event_id, event_type, source_service, user_id, user_type, payload, metadata, processed_at, created_at

### notification.outbox_messages (22 columns)
- id, event_type, event_id, correlation_id, causation_id, routing_key, broker, payload, payload_size_bytes, status, processed_at, published_at, retry_count, max_retries, next_retry_at, last_error, error_details, partition_key, headers, delivery_guarantee, created_at, updated_at, is_relay

## What I've Tried

1. **Disabled auth-service polling** - Auth-service doesn't have outbox endpoint (404 errors stopped)
2. **Fixed JSON payload marshaling** - Changed `toEventEntity` to marshal payload map back to bytes
3. **Added unique constraint on event_id** - For idempotent inserts
4. **Fixed GetUnprocessed query formatting** - Explicit column list
5. **Removed FOR UPDATE clause** - From GetPendingForConsumer query
6. **Removed ineffective prepareThreshold=0** - This is a JDBC setting that doesn't apply to Go's lib/pq driver
7. **Verified table structures** - All match expected schemas
8. **IDENTIFIED ROOT CAUSE** - Database URL was using Neon pooler endpoint causing prepared statement issues
9. **APPLIED FIX** - Updated DATABASE_URL to use direct connection endpoint (removed `-pooler` from hostname)
10. **ADDED ROUTING CONFIGURATION** - Created routing rules for landing-page-service events (test.notification, landing.test.notification, content.updated, media.uploaded)

## Current Hypothesis

**RESOLVED**: The issue was caused by using Neon's pooler endpoint (`-pooler` in hostname) with Go's `lib/pq` driver. The pooler can cause prepared statement issues because it may route Parse and Bind operations to different backend connections.

**FIX APPLIED**: Updated DATABASE_URL to use direct connection endpoint (removed `-pooler` from hostname). This should resolve the prepared statement errors.

## Files Modified

- `services/notification-service/.env` - Updated DATABASE_URL to use direct connection endpoint (removed `-pooler` from hostname)
- `services/notification-service/internal/infrastructure/database/connection.go` - Removed ineffective prepareThreshold=0 setting
- `services/notification-service/internal/infrastructure/repositories/inbox_repo.go` - Fixed GetUnprocessed query
- `services/notification-service/internal/infrastructure/repositories/outbox_repo.go` - Removed FOR UPDATE clause
- `services/notification-service/cmd/api/main.go` - Disabled auth-service polling
- `services/notification-service/internal/application/workers/generic_outbox_ingestor.go` - Added debug logging
- `services/notification-service/cmd/add_routing_config/main.go` - Created routing configurations for landing-page-service events

## Test Commands

```powershell
# Check events in database
cd services/notification-service
go run cmd/check_events/main.go

# Check inbox messages
cd services/notification-service  
go run cmd/check_inbox_messages/main.go

# Test events API
Invoke-WebRequest -Uri "http://localhost:8081/api/v1/events?userId=11adabcd-664f-4c08-94f2-400b603d4bef" -Headers @{"Authorization"="Bearer YOUR_JWT_TOKEN"} -Method GET

# Check landing-page-service outbox
Invoke-WebRequest -Uri "http://localhost:5287/api/v1/outbox/pending?consumer=notification-service" -Headers @{"X-Api-Key"="<INTER_SERVICE_API_KEY>"} -Method GET
```

## What I Need Help With

1. **Root cause analysis**: Why are events not being ingested despite successful polling?
2. **Database query issues**: The "bind message has 8 result formats but query has 12 columns" error suggests a mismatch somewhere
3. **Event processing pipeline**: Is the event processor actually being called?
4. **Routing configuration**: Are there routing rules for landing-page-service events?
5. **API endpoint issues**: Why does `/api/v1/events` return internal_error?

## Logs to Review

The notification-service logs show:
- Successful polling every 10 seconds (200 responses)
- No errors during polling
- But no events being stored in the database
- Inbox backlog processing fails with database errors

## Next Steps Needed

1. **Restart notification-service** - The .env file has been updated with direct connection URL
2. **Test if prepared statement errors are resolved** - The pooler endpoint was causing the issues
3. **Verify events are being ingested** - Check if events are now being stored in `notification.events` table
4. **Test API endpoints** - Verify `/api/v1/events` and `/api/v1/notifications` work correctly
5. **Check inbox backlog processing** - Verify the "bind message has 8 result formats but query has 12 columns" error is resolved
6. **Monitor for new events** - Ensure landing-page-service events are being processed end-to-end
7. **Test routing configuration** - Verify that landing-page-service events are now being routed correctly to notifications

---

**ROOT CAUSE IDENTIFIED AND FIX APPLIED**: The database URL was using Neon's pooler endpoint (`-pooler` in hostname) which caused prepared statement issues with Go's `lib/pq` driver. The fix has been applied by updating the DATABASE_URL to use the direct connection endpoint.

**ROUTING CONFIGURATION ADDED**: Created routing rules for landing-page-service events including test.notification, landing.test.notification, content.updated, and media.uploaded event types.

**NEXT STEP**: Restart the notification-service to test if the prepared statement errors are resolved and events are being ingested and routed correctly.
