
Architecture Directive: Distributed REST Transactional Outbox PatternThis directive defines the communication standards for services within the portfolio ecosystem. It outlines how state changes are safely published and consumed over HTTP REST using the Transactional Outbox Pattern, replacing external message brokers (Kafka/RabbitMQ) with database-backed staging and polling loops.1. Primary Operational PrinciplesTransactional Outbox Guarantee: Domain database updates and outbound events MUST be committed inside a single database transaction. No event is ever emitted purely in-memory or directly over an external network call prior to database persistence.Producer Agnosticism: Producers emit facts (what happened) without awareness of down-stream consumers. They expose stateless, authenticated read-endpoints for pending outbox items and accept completion acknowledgments (ACKs).Pull-Based Ingestion (10s Loop): Consumers poll publisher outbox endpoints at regular intervals (standard interval: 10 seconds). Consumers own their reading offset, local deduplication state, and processing logic.At-Least-Once Delivery & Idempotency: Network transport assumes messages can arrive multiple times. Consumers MUST check incoming event IDs against local persistence or cache state before executing domain side-effects.2. Core Schemas & Data StructuresAuth-Service Database (OutboxMessages)When auth-service executes a domain state change (e.g., user signup, OAuth login), it writes an entry to OutboxMessages within the active EF Core transaction.ColumnTypeNullableRoleIduuidNOPrimary key; global unique identifier for the event.EventTypecharacter varyingNONamespaced domain event (e.g., social.user.loggedin, user.registered).RoutingKeycharacter varyingNORouting identifier used by consumers for filtering.Brokercharacter varyingNOSet to api (formerly rabbitmq / kafka).PayloadtextNOSerialized JSON containing domain details.CreatedAttimestamp with time zoneNOUTC creation timestamp.ProcessedAttimestamp with time zoneYESUpdated when acknowledged by consumers or internal sweepers.RetryCountintegerNOCount of delivery/retry attempts.ErrortextYESDiagnostic message if processing encounters faults.IsProcessedbooleanYESStatus flag (false = pending consumption).Notification-Service Database (outbox_messages)The notification-service receives events from auth-service via REST, stages them into its local outbox_messages table, and transforms them into user notifications according to event_routing_config.  

+-----------------------------------------------------------------------+
  |                   NOTIFICATION-SERVICE DATABASE                       |
  +-----------------------------------------------------------------------+
  |  event_routing_config                                               |
  |  --------------------                                               |
  |  * id (int)                                                           |
  |  * source_service ("auth-service")                                    |
  |  * event_type ("social.user.loggedin")                                |
  |  * notification_type ("security_alert")                               |
  |  * title_template ("New social login detected")                       |
  |  * message_template ("Login from {{clientIp}} via {{loginMethod}}")   |
  +----------------------------------+------------------------------------+
                                     |
                                     v
  +----------------------------------+------------------------------------+
  |  outbox_messages (Inbox Staging)                                      |
  |  --------------------------------                                     |
  |  * id (uuid)                                                          |
  |  * event_id ("59ea4b3e-2a04-4566-bf5d-a89145633b23")                  |
  |  * event_type ("social.user.loggedin")                              |
  |  * payload (jsonb)                                                    |
  |  * status ("Pending" -> "Processed")                                  |
  +----------------------------------+------------------------------------+
                                     |
                                     v
  +----------------------------------+------------------------------------+
  |  notifications (Final Record)                                         |
  |  ----------------------------                                         |
  |  * id (uuid: "1b884ec0-19d0-424e-9526-d42fe27294f5")                    |
  |  * user_id ("9af8d9e4-6e43-45be-a0ff-d781526cfc9f")                     |
  |  * user_type ("social_user")                                          |
  |  * title ("New social login detected")                                |
  |  * message ("Login from ::1 via Google on 2026-09-05 19:26:13")       |
  +-----------------------------------------------------------------------+

Key Schema Attributesevent_routing_config: Maps incoming raw events (source_service, event_type) to human-readable template outputs (title_template, message_template).outbox_messages: Acts as the local inbox/outbox buffer. The column event_id holds the publisher's event UUID for strict deduplication.notifications: Holds the user-facing alert data. Field user_type enforces standard roles (admin, social_user, blog_author, system, user).3. Producer-Consumer Interaction Protocol+----------------+                              +-----------------------+
|  auth-service  |                              |  notification-service |
+-------+--------+                              +-----------+-----------+
        |                                                   |
        | 1. User logs in -> Write to OutboxMessages        |
        |    (IsProcessed = false)                          |
        |                                                   |
        | <--- 2. GET /api/outbox/pending?limit=20 ---------+
        |         (Every 10 seconds via Poller)             |
        |                                                   |
        | ---- 3. Return JSON [ { Id, EventType, Payload } ]+
        |                                                   |
        |                                                   | 4. Stage to local inbox
        |                                                   |    5. Deduplicate (Redis / DB)
        |                                                   |    6. Process & Save Notification
        |                                                   |
        | <--- 7. POST /api/outbox/ack [ EventIDs ] --------+
        |                                                   |
        | 8. Mark OutboxMessages                            |
        |    (IsProcessed = true, ProcessedAt = NOW)        |
        +                                                   +

Execution StepsState Mutation & Event Emission (Producer): The producing service updates its domain model and appends an unconsumed event row to OutboxMessages inside the same database transaction.Polling Loop (Consumer): The consuming service runs a background worker loop every 10 seconds, executing GET /api/outbox/pending?limit=20 against the publisher's REST endpoint using an internal service-to-service API key.Local Ingestion & Staging (Consumer): Incoming events are persisted into the consumer's local staging table (outbox_messages).Deduplication Check (Consumer): Before processing domain side-effects, the consumer verifies that event_id does not exist in Redis or its local completed inbox.Domain Execution (Consumer): Event handlers parse the JSON payload, evaluate routing rules (event_routing_config), render templates, and write business records (e.g., notifications).Acknowledgment (Consumer -> Producer): Upon successful database commit, the consumer calls POST /api/outbox/ack with the array of processed Id values.Outbox Clearance (Producer): The producer sets IsProcessed = true and records ProcessedAt on the matching OutboxMessages rows.4. Expanding the Ecosystem: Dual Producer/Consumer Services (e.g., Community Blog Platform)Complex services (such as an upcoming Community Blog platform) act simultaneously as Receivers (consuming events from auth-service or notification-service) and Givers (publishing blog domain events for other systems to consume).                            DUAL-ROLE ARCHITECTURE
                            
    CONSUMER ROLE                                         PUBLISHER ROLE
  (Receives User Events)                               (Emits Blog Events)
  
+--------------------+                               +--------------------+
|    auth-service    |                               | community-blog-svc |
+---------+----------+                               +---------+----------+
          |                                                    |
          | GET /api/outbox/pending                            | Writes to local
          v                                                    | OutboxMessages
+--------------------+                                         v
| community-blog-svc | -- Reads User ID & Roles              +--------------------+
|  (Inbox Poller)    | -- Creates Blog Author Profile        | Outbox Messages    |
+--------------------+                                       | - blog.post.created|
                                                             | - blog.comment.add |
                                                             +---------+----------+
                                                                       |
                                                                       | GET /api/outbox/pending
                                                                       v
                                                             +--------------------+
                                                             | notification-svc   |
                                                             | (Notifies Author)  |
                                                             +--------------------+

1. The Blog Service as a Consumer (Receiver Role)Goal: Create local author profiles when users register or update profiles in auth-service.Implementation: The Blog service runs an internal AuthOutboxPollerService. Every 10 seconds, it queries auth-service's outbox for event types like user.registered or social.user.loggedin, provisions the author profile in its local PostgreSQL instance, and sends ACKs back to auth-service.2. The Blog Service as a Producer (Giver Role)Goal: Notify users when someone comments on their article or when an article is published.Implementation:The Blog service maintains its own OutboxMessages database table.When a user creates a blog comment, the application saves the comment row to blog_comments and an event row to OutboxMessages (EventType = "blog.comment.created") within a single SQL transaction.The Blog service exposes two endpoints:GET /api/v1/outbox/pending (protected by API key)POST /api/v1/outbox/ackThe notification-service configures its worker loop to poll community-blog-svc every 10 seconds, fetching blog.comment.created events and rendering notifications for article authors.5. Architectural Checklist for New ServicesWhen creating a new microservice in this ecosystem, ensure the following setup is completed:[ ] Outbox Table Provisioning: Create an OutboxMessages table in the new service's database containing standard transactional columns (Id, EventType, Payload, IsProcessed, CreatedAt).[ ] Outbox REST Controller: Implement read endpoints (GET /api/outbox/pending) and update endpoints (POST /api/outbox/ack) secured by service-to-service authentication.[ ] Transactional Enlistment: Ensure domain service code appends to OutboxMessages within the main database transaction block rather than outside of it.[ ] Poller Background Worker: If consuming from other services, register a 10-second polling background worker (BackgroundService in C# / worker goroutine in Go).[ ] Deduplication Order: Ensure Redis/Database deduplication checks occur before processing, but mark items as processed in Redis only after the target database transaction succeeds.[ ] Strict Constraint Alignment: Enforce standardized string constants across all service schemas (e.g., snake_case social_user across database constraints and code parsing fallback branches).


📋 COMPREHENSIVE ARCHITECTURE DIRECTIVE FOR FUTURE SERVICES
🏗️ 1. THE GIVER: How Auth-Service Publishes Events
1.1 The Outbox Pattern (Event Storage)
Auth-service uses the Transactional Outbox Pattern to publish events. Events are stored in the OutboxMessages table during the same database transaction as the business operation (login, logout, registration, etc.).

Table Structure:

sql
\d "OutboxMessages"
I'll run this query to show you the exact table structure:

sql
SELECT 
    column_name, 
    data_type, 
    is_nullable
FROM information_schema.columns 
WHERE table_name = 'OutboxMessages' 
ORDER BY ordinal_position;
1.2 How Events Are Created
When a user performs an action (login, logout, register, profile update), the handler creates an outbox entry:

csharp
// Example: LoginAdminHandler.cs
await OutboxHelper.AddToOutboxAsync(
    _outboxRepository,
    eventType: "admin.loggedin",
    routingKey: "admin.loggedin",
    payload: loginPayload,
    userId: admin.Id.ToString(),
    userType: "admin"
);
Key points:

Broker = "api" (not "kafka" or "rabbitmq")

IsProcessed = false (pending delivery)

The event stays in the table until acknowledged

1.3 The Publishing Endpoint (How Consumers Get Events)
Auth-service exposes two endpoints that ANY service can use:

Endpoint	Method	Purpose
/api/outbox/pending	GET	Fetch unprocessed events
/api/outbox/ack	POST	Acknowledge processed events
Security: Both endpoints require X-Api-Key header.

GET /api/outbox/pending Example:

bash
curl -H "X-Api-Key: your-api-key" "http://localhost:5000/api/outbox/pending?limit=20"
Response:

json
{
  "messages": [
    {
      "id": "bdc3368b-f5a9-48c7-955b-b4d8b35ad38e",
      "eventType": "admin.loggedin",
      "routingKey": "admin.loggedin",
      "payload": "{...event data...}",
      "createdAt": "2026-09-04T19:24:04.941745Z"
    }
  ],
  "count": 1
}
POST /api/outbox/ack Example:

bash
curl -X POST -H "X-Api-Key: your-api-key" \
  -H "Content-Type: application/json" \
  -d '{"messageIds": ["bdc3368b-f5a9-48c7-955b-b4d8b35ad38e"]}' \
  "http://localhost:5000/api/outbox/ack"
1.4 Important: Auth-Service Does NOT Know About Consumers
Auth-service does not care who consumes the events. It simply:

Stores events in OutboxMessages with IsProcessed = false

Exposes them via /api/outbox/pending

Marks them as processed when acknowledged via /api/outbox/ack

This is the key to decoupling! Any service can consume these events by:

Polling /api/outbox/pending

Processing the events

Acknowledging with /api/outbox/ack

📥 2. THE CONSUMER: How Services Consume Events
2.1 The Inbox Pattern (Idempotent Consumption)
Every consumer service should maintain an inbox_messages table to ensure idempotent processing.

Current Notification-Service Inbox Table:

sql
SELECT 
    column_name, 
    data_type, 
    is_nullable
FROM information_schema.columns 
WHERE table_name = 'inbox_messages' 
ORDER BY ordinal_position;
I'll run this query to show you the exact structure:

sql
SELECT 
    column_name, 
    data_type, 
    is_nullable
FROM information_schema.columns 
WHERE table_name = 'inbox_messages' 
ORDER BY ordinal_position;
2.2 How a Consumer Works
Notification-service's Consumer Flow:

Poll Every 10 Seconds:

go
// auth_outbox_ingestor.go
func (s *AuthOutboxIngestorService) Start(ctx context.Context) {
    ticker := time.NewTicker(10 * time.Second)
    for {
        select {
        case <-ticker.C:
            s.pollAndIngest(ctx)
        }
    }
}
Fetch Pending Events:

go
func (s *AuthOutboxIngestorService) fetchPendingMessages(ctx context.Context) {
    url := fmt.Sprintf("%s/api/outbox/pending?limit=%d", 
        s.authServiceURL, s.batchSize)
    req.Header.Set("X-Api-Key", s.apiKey)
    // ... HTTP request
}
Store in Inbox (Idempotent):

sql
INSERT INTO inbox_messages (id, event_id, event_type, routing_key, payload, received_at, processed, created_at)
VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
ON CONFLICT (event_id) DO NOTHING
RETURNING id;
Process Event:

Parse payload

Check routing configuration (if needed)

Create business objects (notifications, activities, etc.)

Save to database

Acknowledge:

go
func (s *AuthOutboxIngestorService) acknowledgeMessages(ctx context.Context, messageIds []uuid.UUID) error {
    url := fmt.Sprintf("%s/api/outbox/ack", s.authServiceURL)
    req.Header.Set("X-Api-Key", s.apiKey)
    // ... HTTP POST with messageIds
}
🔄 3. SERVICES AS BOTH GIVER AND CONSUMER
3.1 The Dual Role Pattern
Your future Blog-Service will need to:

Consume events from Auth-Service (like Notification-Service does)

Produce events for other services to consume

This means Blog-Service needs:

Inbox tables (to consume from others)

Outbox tables (to produce for others)

3.2 Blog-Service as a Consumer
Blog-Service will consume events from Auth-Service:

Events Blog-Service might consume:

admin.loggedin → Track user sessions

social.user.loggedin → Track user activity

admin.loggedout → Session tracking

Implementation:

go
// Blog-Service's consumer (same pattern as notification-service)
type BlogAuthIngestor struct {
    authServiceURL string
    apiKey         string
    inboxRepo      InboxRepository
}

func (s *BlogAuthIngestor) pollAndIngest(ctx context.Context) {
    // 1. GET /api/outbox/pending
    messages := s.fetchPendingMessages(ctx)
    
    // 2. Store in blog_inbox_messages
    for _, msg := range messages {
        s.inboxRepo.InsertIfNotExists(ctx, msg)
    }
    
    // 3. Process events
    for _, msg := range messages {
        s.processEvent(ctx, msg)
    }
    
    // 4. ACK to auth-service
    s.acknowledgeMessages(ctx, messageIds)
}
3.3 Blog-Service as a Giver
Blog-Service will also produce events for other services:

Events Blog-Service might produce:

blog.post.published → Activity-Service can log this

blog.comment.created → Notification-Service can notify users

blog.post.deleted → Analytics-Service can track

Implementation:

Create Outbox Table in Blog-Service:

sql
-- Blog-Service's outbox table
CREATE TABLE blog_outbox_messages (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    event_id UUID NOT NULL,
    event_type VARCHAR(100) NOT NULL,
    routing_key VARCHAR(100) NOT NULL,
    payload JSONB NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT NOW(),
    processed_at TIMESTAMP WITH TIME ZONE,
    retry_count INT DEFAULT 0,
    error TEXT,
    is_processed BOOLEAN DEFAULT false
);

CREATE INDEX idx_blog_outbox_unprocessed ON blog_outbox_messages (is_processed, created_at);
Create Event in Blog-Service:

go
// In CreatePostHandler.go
func (h *CreatePostHandler) Handle(ctx context.Context, cmd CreatePostCommand) error {
    // 1. Save post
    post := h.postRepo.Create(cmd.Post)
    
    // 2. Create outbox event
    event := OutboxMessage{
        ID:         uuid.New(),
        EventID:    uuid.New(),
        EventType:  "blog.post.published",
        RoutingKey: "blog.post.published",
        Payload:    map[string]interface{}{
            "postId": post.ID,
            "title": post.Title,
            "authorId": post.AuthorId,
            "publishedAt": post.PublishedAt,
        },
    }
    h.outboxRepo.Create(event)
    
    // 3. Commit transaction
    h.unitOfWork.Commit()
}
Expose API Endpoints (Same Pattern as Auth-Service):

go
// Blog-Service's outbox API
GET /api/v1/outbox/pending
POST /api/v1/outbox/ack
📊 4. SUMMARY: THE COMPLETE ARCHITECTURE
4.1 Core Tables Across Services
Service	Giver Tables	Consumer Tables
Auth-Service	OutboxMessages	N/A
Notification-Service	outbox_messages (for WebSocket)	inbox_messages
Blog-Service (future)	blog_outbox_messages	blog_inbox_messages
Activity-Service (future)	activity_outbox_messages	activity_inbox_messages
4.2 The Flow
text
┌─────────────────────────────────────────────────────────────────────┐
│                         AUTH-SERVICE (GIVER)                       │
│  ┌──────────────────────────────────────────────────────────────┐  │
│  │ OutboxMessages (Broker="api", IsProcessed=false)            │  │
│  └──────────────────────────────────────────────────────────────┘  │
│  ┌──────────────────────────────────────────────────────────────┐  │
│  │ GET /api/outbox/pending   (fetch unprocessed events)        │  │
│  │ POST /api/outbox/ack      (acknowledge processed events)    │  │
│  └──────────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────────┘
                    │                    │                    │
                    │                    │                    │
        ┌───────────▼──────────┐ ┌──────▼──────────┐ ┌─────▼────────────┐
        │ NOTIFICATION-SERVICE │ │ BLOG-SERVICE    │ │ ACTIVITY-SERVICE │
        │     (CONSUMER)       │ │ (CONSUMER)      │ │    (CONSUMER)    │
        │                      │ │                 │ │                  │
        │ inbox_messages       │ │ blog_inbox      │ │ activity_inbox   │
        │ (every 10s)          │ │ (every 10s)     │ │ (every 10s)      │
        │                      │ │                 │ │                  │
        │ Creates              │ │ Creates         │ │ Creates          │
        │ notifications        │ │ blog posts      │ │ activity logs    │
        └──────────────────────┘ └─────────────────┘ └──────────────────┘

📝 5. IMPLEMENTATION CHECKLIST FOR FUTURE SERVICES
For a Service that Consumes Events (Like Notification-Service):
Required:

□ inbox_messages table with ON CONFLICT (event_id) DO NOTHING
□ Polling worker (every 10 seconds)
□ Fetch from GET /api/outbox/pending
□ Store in inbox (idempotent)
□ Process events
□ Acknowledge with POST /api/outbox/ack
Optional:

□ Event routing configuration (like event_routing_config)
□ Template rendering (if creating notifications)
For a Service that Produces Events (Like Auth-Service):
Required:

□ outbox_messages table with Broker="api"
□ Create outbox entries during business transactions
□ Expose GET /api/outbox/pending endpoint
□ Expose POST /api/outbox/ack endpoint
□ API key authentication for both endpoints
For a Service that Does BOTH (Like Blog-Service):
Required:

□ blog_outbox_messages (to produce events)
□ blog_inbox_messages (to consume events)
□ Polling worker (to consume from auth-service)
□ Outbox endpoint (to let others consume)
□ Both give and receive patterns implemented
🔐 6. SECURITY: API Keys
All services should use the same API key for inter-service communication:

env
# Auth-Service .env
InterService__ApiKey=<INTER_SERVICE_API_KEY>

# Notification-Service .env
InterService__ApiKey=<INTER_SERVICE_API_KEY>

# Blog-Service .env (future)
InterService__ApiKey=<INTER_SERVICE_API_KEY>
This ensures any service can authenticate with any other service.

🎯 7. KEY PRINCIPLES TO REMEMBER
Auth-Service doesn't know its consumers - It just exposes events via API

Consumers poll for events - They don't wait for pushes

Inbox pattern ensures idempotency - ON CONFLICT (event_id) DO NOTHING

Outbox pattern ensures durability - Events persist until acknowledged

Every service can be both giver and receiver - Just implement both patterns

API key auth is simple and effective - One key for all services

📋 8. VERIFICATION QUERIES
To check if your service is consuming properly:
sql
-- Check unprocessed inbox messages
SELECT event_id, event_type, processed, created_at 
FROM inbox_messages 
WHERE processed = false;

-- Check processed inbox messages
SELECT event_id, event_type, processed, created_at 
FROM inbox_messages 
WHERE processed = true 
ORDER BY created_at DESC 
LIMIT 10;
To check if your service is producing properly:
sql
-- Check unprocessed outbox messages
SELECT id, event_type, is_processed, created_at 
FROM OutboxMessages 
WHERE is_processed = false;

-- Check processed outbox messages
SELECT id, event_type, is_processed, processed_at 
FROM OutboxMessages 
WHERE is_processed = true 
ORDER BY created_at DESC 
LIMIT 10;
🚀 9. READY FOR THE FUTURE!
Your architecture is now:

✅ Scalable - Add unlimited consumers without touching auth-service

✅ Decoupled - Services don't know about each other

✅ Idempotent - Duplicate events are safe

✅ Durable - Events persist until acknowledged

✅ Simple - HTTP + database, no complex brokers

✅ Secure - API key authentication between services

Build your Blog-Service with confidence! It can consume from Auth-Service AND produce events for others! 🎉





BEFORE (Traditional Event-Driven with Broker)
text
┌─────────────┐     ┌─────────────────┐     ┌─────────────────┐
│ Auth-Service│────▶│ Kafka/RabbitMQ  │────▶│Notification-Svc│
│  (Producer) │     │   (Broker)      │     │   (Consumer)    │
└─────────────┘     └─────────────────┘     └─────────────────┘
✅ Decoupled

✅ Reliable

❌ Complex setup

❌ Costly

❌ TLS/heartbeat issues

AFTER (Your New Architecture)
text
┌─────────────┐     ┌─────────────────┐     ┌─────────────────┐
│ Auth-Service│────▶│   HTTP API      │────▶│Notification-Svc│
│  (Producer) │     │  + Outbox       │     │   (Consumer)    │
└─────────────┘     └─────────────────┘     └─────────────────┘
       │                   │                         │
       ▼                   ▼                         ▼
   OutboxTable      GET /pending              Poll every 10s
   (Broker=api)     POST /ack                 Store in Inbox
🔍 WHAT MAKES IT EVENT-DRIVEN?
Event-Driven Characteristic	How You Achieve It
Decoupled services	✅ Auth-service doesn't know about notification-service consumers
Asynchronous processing	✅ Notification-service polls independently (every 10s)
At-least-once delivery	✅ Outbox pattern + idempotent inbox
Durability	✅ Events persisted in OutboxMessages table
Retry mechanism	✅ Events stay unprocessed until acknowledged
Idempotency	✅ Inbox deduplication via Redis + DB constraint
🎯 THE KEY INSIGHT
The API + Outbox pattern replaces the broker but preserves all event-driven benefits:

Feature	Kafka/RabbitMQ	Your HTTP + Outbox
Decoupling	✅	✅
Async	✅	✅
Durability	✅	✅
Retry	✅	✅
Idempotency	✅	✅
Complexity	🔴 High	🟢 Low
Cost	🔴 Expensive	🟢 Free tier friendly
Setup	🔴 Complex	🟢 Simple HTTP
📝 THE FLOW EXPLAINED
Step 1: Auth-Service Publishes Event
text
Login → OutboxMessages (Broker="api", IsProcessed=false)
Instead of: Publishing to Kafka topic
You do: Writing to database table

Step 2: Notification-Service Discovers Events
text
GET /api/outbox/pending (every 10s)
Instead of: Consuming from Kafka topic
You do: HTTP GET with API key

Step 3: Notification-Service Acknowledges
text
POST /api/outbox/ack
Instead of: Kafka consumer commit
You do: HTTP POST with processed IDs

🏆 WHY THIS IS GENIUS
No broker management - No Kafka/RabbitMQ to maintain

No TLS/heartbeat issues - Just HTTP requests

Free-tier friendly - No cloud broker costs

Simple debugging - Just check database tables

Easy monitoring - SQL queries show pending events

Works anywhere - Any service can poll the API

Future-proof - Add more consumers with zero code changes

🔄 ADDING MORE CONSUMERS
Want to add Activity-Service?
sql
-- Just add a new route in EventRoutes!
INSERT INTO EventRoutes (EventType, TargetService, TargetEndpoint) 
VALUES ('admin.loggedin', 'activity-service', 'http://localhost:8082/api/activity');
Activity-Service will:
Poll GET /api/outbox/pending

Process events

Acknowledge with POST /api/outbox/ack

Zero changes to auth-service! 🎉

📊 FINAL ARCHITECTURE DIAGRAM
text
┌─────────────────────────────────────────────────────────────────┐
│                     AUTH-SERVICE                               │
│  ┌──────────────┐    ┌──────────────────────┐                  │
│  │  Login/Logout │───▶│   OutboxMessages     │                  │
│  │  Social Auth  │    │   (Broker="api")     │                  │
│  └──────────────┘    └──────────┬───────────┘                  │
│                                 │                              │
│  ┌──────────────────────────────▼──────────────────────────┐   │
│  │           /api/outbox/pending  (GET)                    │   │
│  │           /api/outbox/ack      (POST)                   │   │
│  └──────────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────────┘
                                 │
                                 │ HTTP (API Key Auth)
                                 │ Every 10 seconds
                                 ▼
┌─────────────────────────────────────────────────────────────────┐
│                   NOTIFICATION-SERVICE                         │
│                                                               │
│  ┌──────────────────────────────────────────────────────────┐ │
│  │  1. Poll /api/outbox/pending                            │ │
│  │  2. Store in inbox_messages (idempotent)               │ │
│  │  3. Process via EventProcessor                          │ │
│  │  4. Render templates from event_routing_config         │ │
│  │  5. Create notification                                │ │
│  │  6. Acknowledge with /api/outbox/ack                   │ │
│  │  7. Expose via /api/v1/notifications                   │ │
│  └──────────────────────────────────────────────────────────┘ │
└─────────────────────────────────────────────────────────────────┘

