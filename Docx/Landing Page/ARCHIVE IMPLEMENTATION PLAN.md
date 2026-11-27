PRE‑1.0 IMPLEMENTATION PLAN
Event hub stabilization — full roadmap for the work between Phase 0 and Phase 1
Status: planning document. No code written from it yet.
Format: mirrors the Phase 0 layout — every item carries purpose, files, the change, and the verification.
Scope: the archive items A2, A3, A6, A7, A8, plus the relay rules.
Out of scope: Phase 1 features (content endpoints, authorization, author profiles, observability endpoints) — those are in the Phase 1 plan, referenced where a pre‑1.0 item feeds them.

PART 0 — THE OVERVIEW
0.1 What this phase achieves, in one paragraph
notification-service becomes the app's authoritative event hub with per-consumer fan-out. auth-service is not touched. landing-page-service stops competing with notification for auth's events and instead consumes them through notification. The user's notification preferences are reviewed and extended so a user can turn off notifications by scope. The delete endpoints are reviewed and extended so a user can remove notifications that exist. landing's outbox begins emitting content events that notification consumes. When the phase ends, every producer has one consumer, the hub fans out to every other service, and the event backbone is stable enough that Phase 1 features can be built on it without rewiring.

0.2 The governing principles
Four design rules. Every item in this plan obeys them.

P1 — Unconditional emission, conditional creation. A service emits an event when a domain fact happens. Whether that event becomes a user-facing notification is decided by notification-service, using the user's preferences. Emitters do not know about preferences. Adding a new consumer never requires changing auth or landing.

P2 — One producer, one consumer; fan-out only at the hub. No service consumes from more than one upstream producer directly. auth-service is consumed only by notification-service. Every other service consumes only from notification-service. If a future service needs another service's data, the hub delivers it — the requesting service does not reach into the other producer's outbox.

P3 — Notification is not a general-purpose message bus. A service that needs data from another service must not route the request through notification. Notification relays events so consumers can read them from one place. It does not mediate inter-service requests. If two services need to talk directly, they do so directly, not through notification.

P4 — The relayer never consumes its own relayed events. When notification relays an auth event into its own outbox, its own poller must skip it. A distinct marker or topic distinguishes relayed events from produced events.

0.3 The sequence
text
Pre-1.0.1  read the preference, routing, and delete code              (reading only)
Pre-1.0.2  fan-out schema in notification's outbox                    (Go, schema)
Pre-1.0.3  consumer-aware /pending and /ack                           (Go, endpoints)
Pre-1.0.4  relay auth events into notification's outbox               (Go, logic)
Pre-1.0.5  poller in notification for landing's outbox                (Go, worker)
Pre-1.0.6  repoint landing's poller to notification                   (C#, small edit)
Pre-1.0.7  preference model review and extension                      (Go, domain)
Pre-1.0.8  delete endpoint review and extension                       (Go, endpoints)
Pre-1.0.9  landing's outbox emits content events consumed by notification (C#, emission)
Why this order. 1.0.2–1.0.3 are storage and endpoints; nothing can use them until they exist. 1.0.4–1.0.5 are the hub's relay and its second poller; they depend on 1.0.2–1.0.3. 1.0.6 is the small landing edit that consumes the hub — it depends on the hub being ready. 1.0.7–1.0.8 are notification's own preference and delete work, done after the event flow is stable. 1.0.9 is last: it is the counter-flow, and it makes no sense until the hub is ready to read it.

PART 1 — PRE‑1.0.1 — THE READING PASS
Service: notification-service (Go). Reading only — no code written.

Purpose. Establish the machine's truth about what notification-service already does, so the plans for 1.0.7 (preferences) and 1.0.8 (delete) design the gap, not a duplicate of what exists.

Files to read.

text
services/notification-service/internal/domain/entities/preference.go
services/notification-service/internal/api/handlers/preference_handler.go
services/notification-service/internal/api/handlers/notification_handler.go
services/notification-service/internal/infrastructure/messaging/repositories/preference_repo.go
services/notification-service/internal/application/services/event_processor.go   (partly read already)
services/notification-service/internal/domain/entities/routing.go
services/notification-service/migrations/001_init_notification_schema.sql
services/notification-service/notification_schema.sql
The questions the reading must answer.

Preferences. What scopes does the model support today — global, per-service, per-event-type, per-table? Is there a preference keyed by service? By notification type? Both?

Routing. What does event_routing_config control? Does it already express per-user or per-event-type rules, or is it a global table? Does it assume any knowledge of the emitter's internals?

Delete. What endpoints exist? Single and bulk? By user? By service? By type? Does delete clean up related rows — preferences, delivery records, analytics entries — or leave orphans?

In-flight delivery. If a notification is deleted while a delivery is being processed, what happens? Does the design have an in-flight state, or does delete race?

Where preferences are checked in event_processor.go. The order and the granularity. What does IsServiceMuted cover? What does IsNotificationTypeMuted cover? Are they already scoped enough?

What the reading produces. A written summary — "exists / missing / the gap" — reviewed before 1.0.7 and 1.0.8 are designed. It is the only item in this phase whose output is a document rather than code.

Verification. The summary is reviewed and the gaps named. Then 1.0.7 and 1.0.8 get their exact designs.

PART 2 — PRE‑1.0.2 — FAN-OUT SCHEMA
Service: notification-service (Go). Schema migration.

Purpose. Give notification's outbox the ability to serve multiple consumers, each with its own processed state. Today the outbox has a single processed flag; two consumers polling the same row race. The fan-out table removes the race.

Files touched.

services/notification-service/migrations/ — a new migration file.

services/notification-service/internal/domain/entities/outbox.go — no change to the entity itself, but a related OutboxMessageConsumer entity is added (in a new file or the same file).

services/notification-service/internal/infrastructure/messaging/repositories/outbox_repo.go — new methods for consumer-scoped queries.

The schema.

sql
CREATE TABLE notification.outbox_message_consumers (
    outbox_message_id  uuid        NOT NULL,
    consumer_id        varchar(50) NOT NULL,
    processed_at       timestamptz,
    error              text,
    PRIMARY KEY (outbox_message_id, consumer_id)
);

CREATE INDEX ix_outbox_consumers_pending
    ON notification.outbox_message_consumers (consumer_id, processed_at)
    WHERE processed_at IS NULL;
Column notes.

outbox_message_id references notification.outbox_messages(id). A foreign key with ON DELETE CASCADE is appropriate — if the outbox row is hard-deleted, its consumer rows go with it.

consumer_id is the caller's identity: landing-page-service, blog-service, ai-service. A varchar(50) is enough for a service name.

processed_at — null means "this consumer has not processed this row." Non-null means it has.

error — optional last failure reason for this consumer on this row. Useful for a consumer that repeatedly fails a specific event.

The primary key is the pair. One row per consumer per message.

The partial index answers the pending query: WHERE consumer_id = X AND processed_at IS NULL, ordered by the outbox row's created_at.

What this achieves. When landing calls /pending?consumer=landing-page-service, notification looks up rows that have no consumer row for landing with a non-null processed_at. Landing ACKs, and its consumer row is stamped. Blog calls with its own id, sees the same events, ACKs on its own row. No race. Each event reaches every consumer once.

Verification.

The migration applies cleanly to a fresh schema and to the existing schema.

A row inserted into outbox_messages and two consumer rows inserted against it: both consumers see the row; ACKing one does not remove it from the other's view.

The partial index is used by the pending query (EXPLAIN shows an index scan).

Libraries used: none. Go schema and repository work.

PART 3 — PRE‑1.0.3 — CONSUMER-AWARE ENDPOINTS
Service: notification-service (Go). HTTP handler changes.

Purpose. Expose the fan-out schema through the outbox endpoints, so each consumer can read its own pending set and ACK its own row.

Files touched.

services/notification-service/internal/api/handlers/event_handler.go — the outbox-related handlers (or a dedicated file if the outbox endpoints live elsewhere).

services/notification-service/internal/api/routes/routes.go — the route registration.

services/notification-service/internal/infrastructure/messaging/repositories/outbox_repo.go — the query and the ack.

The endpoint contracts.

GET /api/outbox/pending?consumer={consumerId}&limit=20

Response — unchanged shape, 5 fields per message:

json
{
  "messages": [
    {
      "id":         "e5f6a7b8-...",
      "eventType":  "admin.loggedin",
      "routingKey": "admin.loggedin",
      "payload":    "{...}",
      "createdAt":  "2026-10-05T12:34:56.789Z"
    }
  ],
  "count": 1
}
Behaviour:

If consumer is present, return rows where the consumer has no processed marker.

If consumer is absent, fall back to the current behaviour (single-flag rows). This keeps existing callers working.

limit defaults to 20.

POST /api/outbox/ack

Body:

json
{
  "consumer":  "landing-page-service",
  "messageIds": ["e5f6a7b8-..."]
}
Behaviour:

For each messageId, upsert a row into outbox_message_consumers with consumer_id = consumer, processed_at = now(), error = null.

The upsert uses ON CONFLICT (outbox_message_id, consumer_id) DO UPDATE SET processed_at = now() so a repeated ACK is idempotent.

Return { "acknowledged": N }.

Validation.

Missing consumer → 400 with { "error": "consumer is required" }.

Empty messageIds → 400 with { "error": "messageIds cannot be empty" }.

What this achieves. The fan-out is usable. Each consumer identifies itself; each sees its own pending set; each ACKs on its own row.

Verification.

GET /pending?consumer=A returns all unprocessed rows for A.

POST /ack with consumer: A marks only A's consumer row.

After A's ACK, GET /pending?consumer=A no longer returns that event.

After A's ACK, GET /pending?consumer=B still returns that event — the fan-out is real.

A second POST /ack for the same (message, consumer) pair does not error and does not change the processed timestamp in a way that breaks idempotency (or does — but the response is 200 either way).

GET /pending without consumer returns the old shape — backward compatibility.

Libraries used: none. Go handlers and repository.

PART 4 — PRE‑1.0.4 — RELAY AUTH EVENTS INTO NOTIFICATION'S OUTBOX
Service: notification-service (Go). Processing logic.

Purpose. When notification-service consumes an auth event, it also emits a corresponding event into its own outbox, so downstream consumers — landing today, blog and ai later — receive auth events through the hub.

Files touched.

services/notification-service/internal/application/services/event_processor.go — after processing an auth event into a notification, write a relayed copy into notification's outbox.

services/notification-service/internal/domain/entities/outbox.go — possibly a marker field on the entity to distinguish relayed events from produced events (rule P4).

services/notification-service/internal/infrastructure/messaging/repositories/outbox_repo.go — the write method (likely already exists).

The relay rule — verbatim, with conditions.

Relayed events carry the original event's identity:

eventId — unchanged. Consumers deduplicate on the original ID.

eventType — unchanged (admin.loggedin, not notification.admin.loggedin).

sourceService — unchanged (auth-service, not notification-service).

timestamp — unchanged. The moment the event occurred upstream.

payload — unchanged. The original envelope.

Added fields — relay metadata only:

relayedBy — notification-service.

relayedAt — the moment notification wrote the relayed copy.

The envelope now has these two additional fields. Consumers that do not read them are unaffected. Consumers that do can distinguish the relay from the original.

The loop guard (rule P4).

Notification's own poller must never consume notification's own relayed events. Two ways to enforce it:

Marker field. The outbox row for a relayed event carries a flag — e.g. is_relay = true. Notification's own poller skips rows where is_relay = true and the producer is notification itself.

Topic or routing key prefix. Relayed events are emitted with a routing_key prefix like relay. that notification's own poller explicitly excludes.

Recommendation: the marker field. It is explicit, queryable, and cannot be confused with an actual routing pattern.

Alternative considered and rejected.

An alternative to the relay is to let landing and every future consumer subscribe to auth-service directly, each with its own consumer id, using per-consumer fan-out added to auth's outbox. This removes the relay entirely. It was rejected because:

It requires editing auth-service, which the owner chose to leave untouched.

It couples every consumer to auth-service's schema and endpoint shape. The relay keeps auth-service a single-consumer producer.

The alternative is recorded so a future engineer knows it was considered.

What this achieves. Auth events reach landing (and later blog and ai) through the hub. Landing stops consuming from auth-service directly.

Verification.

Trigger an auth event (login). Notification consumes it and writes a relayed row into its own outbox with the original eventId, eventType, sourceService, timestamp, and payload, plus relayedBy and relayedAt.

Notification's own poller does not pick up the relayed row (the marker is respected).

A consumer polling notification's outbox with consumer=landing-page-service sees the relayed event.

Libraries used: none (Go).

PART 5 — PRE‑1.0.5 — POLLER FOR LANDING'S OUTBOX
Service: notification-service (Go). New background worker.

Purpose. A second poller in notification-service — parallel to the auth-outbox ingestor — that consumes landing's outbox.

Files touched.

services/notification-service/internal/application/workers/ — a new worker file, e.g. landing_outbox_ingestor.go, mirroring auth_outbox_ingestor.go.

services/notification-service/cmd/api/main.go or internal/server/server.go — start the new worker alongside the existing one.

services/notification-service/internal/config/config.go — a LANDING_SERVICE_URL configuration key.

The worker's behaviour.

Mirrors the existing auth ingestor:

Tick every 10 seconds.

Drain the inbox backlog first.

Fetch from landing — GET {LANDING_SERVICE_URL}/api/v1/outbox/pending?consumer=notification-service&limit=N with X-Api-Key.

Insert each into notification's inbox with dedup on event_id.

Dispatch to the event processor.

Mark the inbox row processed.

ACK back to landing — POST {LANDING_SERVICE_URL}/api/v1/outbox/ack with consumer: notification-service and the message ids.

What this achieves. Notification receives landing's domain events and can turn them into notifications.

Verification.

Landing emits an event (via IOutboxEmitter — the mechanism exists from Phase 0).

Notification's new poller consumes it within 10 seconds.

A notification is created (if the routing config and preferences allow).

The ACK reaches landing and landing's outbox row is marked processed for the notification-service consumer — landing's own view of that row is unaffected (landing is a producer here, not a consumer).

Libraries used: none (Go).

PART 6 — PRE‑1.0.6 — REPOINT LANDING'S POLLER TO NOTIFICATION
Service: landing-page-service (C#). Small edit.

Purpose. Landing stops consuming auth-service directly and consumes notification's outbox instead. This is the change the whole pre-1.0 phase exists to make safe.

Files touched.

LandingPageService.Infrastructure/BackgroundServices/AuthInboxPollerJob.cs — renamed to NotificationInboxPollerJob.cs. The poller's logic does not change; two things change:

The base URL — reads NOTIFICATION_SERVICE_URL instead of AUTH_SERVICE_URL.
The pending call adds ?consumer=landing-page-service.
The ACK body includes "consumer": "landing-page-service".
LandingPageService.API/Program.cs — the registration AddHostedService<AuthInboxPollerJob>() becomes AddHostedService<NotificationInboxPollerJob>().

LandingPageService.API/Program.cs — the auth-service-outbox resilience policy is renamed to notification-outbox. The policy definition is otherwise unchanged. The poller's call site changes its policy name argument.

LandingPageService.API/.env — add NOTIFICATION_SERVICE_URL=http://localhost:5001 (or the actual port). Keep AUTH_SERVICE_URL — it may be used by future code, or removed if unused.

What does not change.

The poller's tick interval (10 seconds).

The dedup, dispatch, mark, and ACK flow.

The IInboxProcessor implementation.

The IEventHandlerRegistry.

Landing's own outbox producer endpoints (/api/v1/outbox/pending, /api/v1/outbox/ack).

What this achieves. Landing receives auth events via the hub, not directly. No more competing with notification for auth's rows.

Verification.

Landing's log shows the poller hitting NOTIFICATION_SERVICE_URL every 10 seconds.

A new auth event triggered end-to-end: auth emits → notification consumes and relays → landing consumes the relayed event within 10 seconds → landing's inbox contains it → dispatch runs → ACK to notification.

Notification's outbox_message_consumers table shows a row for landing-page-service.

Landing's inbox row is marked processed.

Libraries used:

Portfolio.Resilience — the poller's outbound calls continue to run under a named policy. The policy is renamed from auth-service-outbox to notification-outbox; the definition is identical.

ApiPilot — not involved in the poller path.

One important note. Landing's own outbox endpoints keep their existing route (/api/v1/outbox/*) and their existing API-key check. Nothing about them changes. The inter-service API key remains the same.

PART 7 — PRE‑1.0.7 — PREFERENCE MODEL REVIEW AND EXTENSION
Service: notification-service (Go). Domain work.

Status: the exact design follows Pre-1.0.1. The plan below names the shape; the reading pass refines it.

Purpose. Ensure a user can turn off notifications at the granularity they need — global, per-service, per-event-type, or per-table — and that notification-service honors it at creation time, not at display time.

Why backend, not frontend. If only the frontend hides, the backend still creates rows, still stores them, still counts them in analytics, and still exposes them to admin queries. The user's intent is "do not create this for me." Only the backend can honor it. The frontend may also hide for immediate feedback, but the authoritative decision is the backend's.

What the reading pass decides.

The current scopes. Does the model already cover global, per-service, per-event-type? If it does, the extension is smaller.

The gap. Which of the four scopes (global, per-service, per-event-type, per-table) is missing?

The check order. In event_processor.go, in what order are preferences checked today — service mute, then type mute, then quiet hours? The extension inserts the new scopes into the same order, before the notification is created.

The likely extension.

If per-event-type exists but per-table does not: add a scope column to the preference table (service, event_type, table_name) and a matching lookup in event_processor.go.

If only global exists: add per-service and per-event-type as a first step; per-table later.

If the current preference table is one row per user: the extension may need one row per (user, scope, scope-value). A decision the reading informs.

The endpoint changes.

User-facing preference endpoints (already in preference_handler.go, to be confirmed and extended):

GET /api/v1/notifications/preferences — read the user's preferences.

PUT /api/v1/notifications/preferences — set them.

DELETE /api/v1/notifications/preferences/{scope}/{value} — clear one.

These endpoints are protected by JWT (the user's identity), not the inter-service API key — they are user-facing, not service-to-service.

What this achieves. Users control their notifications at the right granularity, enforced before creation.

Verification.

Set a preference to mute a service. Trigger an event from that service. Assert no notification row is created.

Clear the preference. Trigger the same event. Assert a notification row is created.

Confirm the check happens before the notification write, not after.

Libraries used: none. Go domain and infrastructure. No .NET library is involved.

PART 8 — PRE‑1.0.8 — DELETE ENDPOINT REVIEW AND EXTENSION
Service: notification-service (Go). Endpoint work.

Status: the exact design follows Pre-1.0.1. The plan names the shape.

Purpose. Ensure a user can remove notifications that exist — single and in bulk — with the accompanying cleanup.

Why this pairs with 1.0.7. Turning off a notification type stops future creation. It does not remove notifications already created. The user needs both controls.

The questions the reading pass answers.

Which delete endpoints exist today?

Does delete clean up related rows — delivery records, analytics entries, cached inbox entries — or leave orphans?

If a notification is mid-delivery when delete is called, what happens? Is there an in-flight state the delete must handle, or does it race?

What is the delete's soft-vs-hard semantics — does it soft-delete (mark deleted) or hard-delete (remove the row)?

The likely endpoints.

DELETE /api/v1/notifications/{id} — single. JWT-protected (the owner).

DELETE /api/v1/notifications?all=true — bulk for the authenticated user.

Optionally: DELETE /api/v1/notifications?service=landing-page-service or ?type=... — scoped bulk.

What this achieves. The user can clear notifications that exist, with the cleanup the design requires.

Verification.

Create three notifications. Delete one — assert one remains, the others' related rows are untouched.

Delete all — assert the user's notifications are gone, related rows are gone or marked, no orphan rows.

Confirm an in-flight delivery is either completed before the delete or safely cancelled — never left half-done.

Libraries used: none. Go HTTP and DB.

A note on the "available in all services" question. The user's intent — a delete capability — lives in notification-service, because notifications live there. Other services do not store notifications; they emit events. The UI calls notification-service for delete. No other service needs a delete endpoint for notifications, because no other service has notifications. This is a correction of the earlier framing: "delete must be available in all services" is true of the notification list, and the notification list is one service's concern.

PART 9 — PRE‑1.0.9 — LANDING'S OUTBOX EMITS CONTENT EVENTS
Service: landing-page-service (C#). Emission.

Purpose. Ensure the events landing emits are the ones notification expects. The mechanism exists from Phase 0. This item confirms the taxonomy and the emitter's use.

Files touched.

LandingPageService.Infrastructure/Outbox/OutboxEmitter.cs — already written. No change expected.

The Phase 1 content controllers (not written yet) will call it. This item lays out the rule, and Phase 1 obeys it.

The rule. Every content mutation writes exactly one outbox row, inside the same transaction as the domain change. The existing OutboxEmitter.EmitAsync is the only path.

The event taxonomy. The events landing emits and the notification routing consumes must agree. From the main plan's Part A.5 event catalog:

landing.intro.created, .updated, .deleted

landing.identity.*

landing.story.*

landing.values.*, .interest.*, .passion.*, .hobbies.*, .beyond_code.*, .quote.*

landing.media.uploaded, landing.media.deleted

landing.page.published, landing.page.unpublished

landing.config.updated

What this achieves. Notification can create notifications for landing events. Phase 1's content endpoints emit them from the first day.

Verification.

A Phase 1 content endpoint (once built) creates a story. Assert one row in landing.outbox_messages with event_type = 'landing.story.created'.

Notification's poller consumes it and creates a notification (subject to routing and preferences).

Libraries used:

Portfolio.Resilience — already used for outbound calls; no new policy needed for the emission path.

ApiPilot — not involved in the emission path (emission writes to landing's own database).

PART 10 — THE ORDER, WHY, AND WHAT DEPENDS ON WHAT
The dependency graph.

text
1.0.1 (read) ─────► informs 1.0.7 and 1.0.8
1.0.2 (schema) ──► 1.0.3 (endpoints) ──► 1.0.5 (poller reads) ──► 1.0.6 (repoint)
1.0.4 (relay) ────► 1.0.5
1.0.6 (repoint) ──► stable event flow
1.0.7 (prefs) ────► 1.0.8 (delete)      (both after hub stable)
1.0.9 (landing emits) ──► ready for Phase 1
Why 1.0.2 before 1.0.3. Schema before endpoints.

Why 1.0.3 before 1.0.4. The relay writes into the fan-out table's producer side; the table must exist.

Why 1.0.4 before 1.0.5. The poller reads rows that the relay produces. Nothing to poll until the relay is in.

Why 1.0.5 before 1.0.6. Landing cannot consume what notification does not yet produce.

Why 1.0.6 before 1.0.7 and 1.0.8. The event flow must be stable before touching preferences or delete — otherwise the work is done against a moving target.

Why 1.0.9 last. It is the counter-flow. It exists so the hub has something to read from landing. Doing it before the hub is ready means emitting into the void.

What each item unblocks.

1.0.6 unblocks all of Phase 1 (Phase 1 assumes events flow through the hub).

1.0.7 unblocks user control over notifications.

1.0.8 unblocks user cleanup of notifications.

1.0.9 unblocks Phase 1's content endpoints.

PART 11 — WHAT IS NOT IN THIS PHASE
Phase 1 items, listed here so they are not confused with pre-1.0.

Phase 1.x — Read six auth-service files. Prepares the authorization design.

Phase 1.y — Authorization: public reads, Admin-only writes.

Phase 1.z — Content endpoints with outbox emission.

Phase 1.f — Author-profile logic from auth events.

Phase 1.g — API-key filter extraction (only if a second surface exists).

Phase 1.h — Resilience health endpoint.

Phase 1.i — Metrics / OpenTelemetry export.

Where each library is used, by phase.

pre-1.0 — every item is Go. No .NET library is used. Portfolio.Resilience is used only by the landing poller's HTTP call after 1.0.6, and only by renaming an existing policy.

Phase 1 — ApiPilot (inbound boundary) and Portfolio.Resilience (outbound pipeline) are used per the table in the earlier assessment.

The two libraries' role, restated. They are landing-page-service's tools. Notification-service is Go and uses Go's idioms. Every service in the design emits and consumes; every service's tools are its own.

PART 12 — THE RULES THE IMPLEMENTATION MUST NEVER BREAK
Carried forward from the master discipline, plus two earned in this design.

Read before write. Every item that touches a file reads its current content first.

Verify after write. Every write re-reads the file. Every schema change is applied and inspected. Every endpoint change is called.

One change, one verification, one report.

The event id is never invented. A relayed event preserves the original eventId.

The relayer never consumes its own output. Rule P4. Enforced by the marker field.

Notification is not a message bus. Rule P3. If two services need to talk directly, they talk directly.

Emission is unconditional. Rule P1. Emitters do not gate on preferences.

One producer, one consumer; fan-out only at the hub. Rule P2.

The producer's API key is a shared secret. Every inter-service call carries X-Api-Key and rejects without it.

The wire format is 5 fields. Every consumer expects it. Adding a field breaks the Go consumer.

PART 13 — WHAT HAPPENS WHEN THIS PHASE ENDS
The event backbone is stable. Every producer has one consumer. The hub fans out to every other service. Preferences are enforced at creation. Delete is available. Landing receives auth events through the hub and emits content events into it.

Then Phase 1 begins. Phase 1 assumes the backbone and builds:

JWT authorization on landing's write endpoints,

the content endpoints,

the author profile handlers,

the resilience health endpoint,

the metrics export.

None of Phase 1 requires changing the event flow. That is the point of doing pre-1.0 first.

PART 14 — WHAT I STILL NEED
Three things before this document becomes the working plan:

The reading pass (Pre-1.0.1). Paste the notification-service files:

text
internal/domain/entities/preference.go
internal/api/handlers/preference_handler.go
internal/api/handlers/notification_handler.go
internal/infrastructure/messaging/repositories/preference_repo.go
internal/domain/entities/routing.go
migrations/001_init_notification_schema.sql
From them, the exact designs for Pre-1.0.7 and Pre-1.0.8 follow.

Confirmation of the loop-guard choice. Marker field on the outbox row, or routing-key prefix. My recommendation: marker field. Confirm.

Confirmation of the rename. AuthInboxPollerJob → NotificationInboxPollerJob, auth-service-outbox policy → notification-outbox. Confirm the rename, or specify keeping the existing names and only changing the URL.

With those three, the plan is executable. Item by item, in the order above, each with its own verification, exactly as Phase 0 was executed.

This is the pre-1.0 roadmap. It names every item, describes what it achieves, lists the files, sketches the design, and states the verification. The three items whose exact shape depends on unread code have their reading step named and their design questions stated — which is what a roadmap does.

Read it. Correct it. Then paste the notification-service preference, routing, and delete files, and I refine Pre-1.0.7 and Pre-1.0.8 into executable form.