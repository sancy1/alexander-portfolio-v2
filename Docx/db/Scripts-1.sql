-- ============================================================================
-- Verification Query: Confirm All 17 Tables Created Successfully
-- ============================================================================

-- Query 1: List all tables
SELECT 
    table_schema,
    table_name,
    table_type,
    CASE 
        WHEN table_name IN (
            'content_block_types', 'content_blocks', 'media_assets', 'media_variants',
            'content_intro', 'content_identity', 'content_story', 'content_values',
            'content_interest', 'content_passion', 'content_hobbies', 'content_beyond_code',
            'content_quote', 'user_landing_config', 'slug_redirects', 'cleanup_queue',
            'audit_log'
        ) THEN '✅ EXPECTED'
        ELSE '⚠️ UNEXPECTED'
    END AS status
FROM information_schema.tables
WHERE table_schema = 'landing_page'
  AND table_type = 'BASE TABLE'
ORDER BY table_name;

-- Query 2: Row counts
SELECT 
    schemaname,
    relname AS table_name,
    n_live_tup AS row_count
FROM pg_stat_user_tables
WHERE schemaname = 'landing_page'
ORDER BY relname;

-- Query 3: Verify seed data
SELECT 
    block_type,
    block_kind,
    display_label,
    sort_priority,
    is_singleton
FROM landing_page.content_block_types
ORDER BY sort_priority;

-- Query 4: Verify triggers
SELECT 
    trigger_schema,
    trigger_name,
    event_object_table,
    event_manipulation
FROM information_schema.triggers
WHERE trigger_schema = 'landing_page'
  AND trigger_name LIKE 'trg_%'
ORDER BY event_object_table, trigger_name;

-- Query 5: Verify indexes (first 50)
SELECT 
    schemaname,
    tablename,
    indexname
FROM pg_indexes
WHERE schemaname = 'landing_page'
ORDER BY tablename, indexname
LIMIT 50;

-- Query 6: Verify foreign keys
SELECT 
    tc.table_schema,
    tc.table_name,
    kcu.column_name AS fk_column,
    ccu.table_name AS referenced_table,
    ccu.column_name AS referenced_column,
    rc.update_rule,
    rc.delete_rule
FROM information_schema.table_constraints tc
JOIN information_schema.key_column_usage kcu
    ON tc.constraint_name = kcu.constraint_name
    AND tc.table_schema = kcu.table_schema
JOIN information_schema.constraint_column_usage ccu
    ON tc.constraint_name = ccu.constraint_name
    AND tc.table_schema = ccu.table_schema
JOIN information_schema.referential_constraints rc
    ON tc.constraint_name = rc.constraint_name
WHERE tc.constraint_type = 'FOREIGN KEY'
  AND tc.table_schema = 'landing_page'
ORDER BY tc.table_name, kcu.column_name;

-- Query 7: Verify CHECK constraints
SELECT 
    conrelid::regclass AS table_name,
    conname AS constraint_name,
    pg_get_constraintdef(oid) AS constraint_definition
FROM pg_constraint
WHERE connamespace = 'landing_page'::regnamespace
  AND contype = 'c'
ORDER BY conrelid::regclass::text, conname;














-- ============================================================================
-- 020_create_inbox_messages.sql
-- Purpose: Consumer staging for events received from other services (primarily auth-service)
--          Mirrors notification.inbox_messages + adds source_service, processed_at,
--          retry_count, error for retry tracking and diagnostics
-- ============================================================================

CREATE TABLE landing_page.inbox_messages (
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    event_id        uuid NOT NULL,
    event_type      varchar(100) NOT NULL,
    routing_key     varchar(100),
    source_service  varchar(50) NOT NULL,
    payload         jsonb NOT NULL,
    received_at     timestamptz NOT NULL DEFAULT NOW(),
    processed       boolean NOT NULL DEFAULT false,
    processed_at    timestamptz,
    retry_count     integer NOT NULL DEFAULT 0,
    error           text,
    created_at      timestamptz NOT NULL DEFAULT NOW(),

    CONSTRAINT chk_inbox_retry_count CHECK (retry_count >= 0),
    CONSTRAINT chk_inbox_processed_consistency CHECK (
        (processed = false AND processed_at IS NULL) OR
        (processed = true  AND processed_at IS NOT NULL)
    )
);

-- The dedup guarantee: at most one row per publisher event id
CREATE UNIQUE INDEX ux_inbox_event_id
    ON landing_page.inbox_messages (event_id);

-- Partial index for the poller's main scan: unprocessed rows, oldest first
CREATE INDEX idx_lp_inbox_unprocessed
    ON landing_page.inbox_messages (received_at)
    WHERE processed = false;

-- Diagnostic: per-producer, per-event-type recent activity
CREATE INDEX idx_lp_inbox_source_event
    ON landing_page.inbox_messages (source_service, event_type, received_at DESC);

-- Handler routing: lookup by event_type
CREATE INDEX idx_lp_inbox_event_type
    ON landing_page.inbox_messages (event_type);

-- Operational dashboards: recent ingestion
CREATE INDEX idx_lp_inbox_received
    ON landing_page.inbox_messages (received_at DESC);

-- Retry scan: rows with errors, oldest first
CREATE INDEX idx_lp_inbox_retry
    ON landing_page.inbox_messages (retry_count, received_at)
    WHERE error IS NOT NULL AND processed = false;

COMMENT ON TABLE landing_page.inbox_messages IS
    'Consumer staging for events from other services. Dedup via UNIQUE (event_id). No CHECK on event_type — new producers must not force a migration.';

COMMENT ON COLUMN landing_page.inbox_messages.event_id IS
    'Publisher event UUID. Dedup key. Never invented client-side.';

COMMENT ON COLUMN landing_page.inbox_messages.source_service IS
    'Identity of the producer service, e.g. auth-service.';

COMMENT ON COLUMN landing_page.inbox_messages.processed IS
    'True after the domain side-effect is committed and the producer has been ACKed.';

COMMENT ON COLUMN landing_page.inbox_messages.processed_at IS
    'Set when processed flips to true. Consistency enforced by chk_inbox_processed_consistency.';

COMMENT ON COLUMN landing_page.inbox_messages.retry_count IS
    'Incremented by the handler on each failed processing attempt. Escalates to error after ceiling.';

COMMENT ON COLUMN landing_page.inbox_messages.error IS
    'Last handler failure message. NULL when the row is healthy.';






-- ============================================================================
-- 021_create_outbox_messages.sql
-- Purpose: Transactional outbox for events landing-page-service emits
--          Consumed by notification-service and future consumers
--          Mirrors notification.outbox_messages shape + uses boolean is_processed
--          (per the Outbox/Inbox Design) + adds source_service
-- ============================================================================

CREATE TABLE landing_page.outbox_messages (
    id                  uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    event_id            uuid NOT NULL,
    event_type          varchar(100) NOT NULL,
    routing_key         varchar(100) NOT NULL,
    broker              varchar(50) NOT NULL DEFAULT 'api',
    source_service      varchar(50) NOT NULL DEFAULT 'landing-page-service',
    correlation_id      uuid,
    causation_id        uuid,
    payload             jsonb NOT NULL,
    payload_size_bytes  bigint,
    is_processed        boolean NOT NULL DEFAULT false,
    processed_at        timestamptz,
    published_at        timestamptz,
    retry_count         integer NOT NULL DEFAULT 0,
    max_retries         integer NOT NULL DEFAULT 5,
    next_retry_at       timestamptz,
    last_error          text,
    error_details       jsonb,
    headers             jsonb NOT NULL DEFAULT '{}'::jsonb,
    delivery_guarantee  varchar(20) NOT NULL DEFAULT 'at_least_once',
    version             integer NOT NULL DEFAULT 1,
    created_at          timestamptz NOT NULL DEFAULT NOW(),
    updated_at          timestamptz NOT NULL DEFAULT NOW(),

    CONSTRAINT chk_outbox_broker CHECK (broker = 'api'),
    CONSTRAINT chk_outbox_source_service
        CHECK (source_service = 'landing-page-service'),
    CONSTRAINT chk_outbox_retry_count CHECK (retry_count >= 0),
    CONSTRAINT chk_outbox_max_retries CHECK (max_retries >= 0),
    CONSTRAINT chk_outbox_retry_ceiling CHECK (retry_count <= max_retries + 5),
    CONSTRAINT chk_outbox_delivery_guarantee
        CHECK (delivery_guarantee IN ('at_least_once', 'at_most_once', 'exactly_once')),
    CONSTRAINT chk_outbox_processed_consistency CHECK (
        (is_processed = false AND processed_at IS NULL) OR
        (is_processed = true  AND processed_at IS NOT NULL)
    ),
    CONSTRAINT chk_outbox_payload_size CHECK (
        payload_size_bytes IS NULL OR payload_size_bytes >= 0
    )
);

-- The event identity is unique — no two outbox rows share an event_id
CREATE UNIQUE INDEX ux_outbox_event_id
    ON landing_page.outbox_messages (event_id);

-- Partial index for the consumer's pending scan
CREATE INDEX idx_lp_outbox_pending
    ON landing_page.outbox_messages (created_at)
    WHERE is_processed = false;

-- Consumer filtering by event type
CREATE INDEX idx_lp_outbox_event_type
    ON landing_page.outbox_messages (event_type, created_at DESC);

-- The sweeper's backoff scan: unprocessed rows that are due for retry
CREATE INDEX idx_lp_outbox_retry
    ON landing_page.outbox_messages (next_retry_at, created_at)
    WHERE is_processed = false AND next_retry_at IS NOT NULL;

-- Escalation scan: rows that have exceeded the retry ceiling
CREATE INDEX idx_lp_outbox_failed
    ON landing_page.outbox_messages (retry_count, created_at)
    WHERE is_processed = false AND retry_count > max_retries;

-- Operational dashboard: recent emission
CREATE INDEX idx_lp_outbox_created
    ON landing_page.outbox_messages (created_at DESC);

-- Distributed tracing: find events by correlation/causation
CREATE INDEX idx_lp_outbox_correlation
    ON landing_page.outbox_messages (correlation_id)
    WHERE correlation_id IS NOT NULL;

CREATE INDEX idx_lp_outbox_causation
    ON landing_page.outbox_messages (causation_id)
    WHERE causation_id IS NOT NULL;

CREATE TRIGGER trg_outbox_updated_at
    BEFORE UPDATE ON landing_page.outbox_messages
    FOR EACH ROW EXECUTE FUNCTION landing_page.set_updated_at();

COMMENT ON TABLE landing_page.outbox_messages IS
    'Transactional outbox for events emitted by landing-page-service. Written inside the same transaction as the domain mutation. No CHECK on event_type — new event types must not force a migration.';

COMMENT ON COLUMN landing_page.outbox_messages.event_id IS
    'Public event UUID. Unique. Mirrored into the payload envelope as eventId. Consumers dedup on this value.';

COMMENT ON COLUMN landing_page.outbox_messages.event_type IS
    'Namespaced event type, e.g. landing.intro.created. Lowercase, dot-separated.';

COMMENT ON COLUMN landing_page.outbox_messages.routing_key IS
    'Usually mirrors event_type. Reserved for future routing nuance.';

COMMENT ON COLUMN landing_page.outbox_messages.broker IS
    'Always api. CHECK-locked. Legacy field kept for schema parity with auth-service and notification-service.';

COMMENT ON COLUMN landing_page.outbox_messages.source_service IS
    'Fixed to landing-page-service. Included for consumer diagnostics; not present in the reference tables.';

COMMENT ON COLUMN landing_page.outbox_messages.correlation_id IS
    'Optional distributed tracing id. Type is uuid (not varchar(255) like notification-service) for tighter validation.';

COMMENT ON COLUMN landing_page.outbox_messages.causation_id IS
    'Optional. The event_id of the inbox event that caused this outbox event, if any. Type is uuid (not varchar(255) like notification-service) for tighter validation.';

COMMENT ON COLUMN landing_page.outbox_messages.payload IS
    'Full event envelope (camelCase): eventId, eventType, sourceService, timestamp, version, userId, userType, priority, correlationId, causationId, payload.';

COMMENT ON COLUMN landing_page.outbox_messages.payload_size_bytes IS
    'Size in bytes of the serialized payload. bigint to accommodate oversized JSON bodies without overflow.';

COMMENT ON COLUMN landing_page.outbox_messages.is_processed IS
    'True after a consumer has ACKed. Set by the ack endpoint. Never set to true by the producer itself.';

COMMENT ON COLUMN landing_page.outbox_messages.published_at IS
    'Set when the row first became visible to a consumer (first pending-scan response). Diagnostic only.';

COMMENT ON COLUMN landing_page.outbox_messages.next_retry_at IS
    'Backoff schedule set by the sweeper. NULL means ready to send.';

COMMENT ON COLUMN landing_page.outbox_messages.error_details IS
    'Structured error context (jsonb) for operator inspection. Human-readable summary in last_error.';

COMMENT ON COLUMN landing_page.outbox_messages.headers IS
    'Reserved for future transport headers. Not currently used by the wire protocol.';

COMMENT ON COLUMN landing_page.outbox_messages.delivery_guarantee IS
    'Declared delivery guarantee. Always at_least_once for this service.';

COMMENT ON COLUMN landing_page.outbox_messages.version IS
    'Optimistic locking counter for administrative updates to the row.';













SELECT table_name, ordinal_position, column_name, data_type,
       character_maximum_length AS max_len, is_nullable, column_default
FROM information_schema.columns
WHERE table_schema = 'landing_page'
  AND table_name IN ('inbox_messages', 'outbox_messages')
ORDER BY table_name, ordinal_position;



SELECT rel.relname AS table_name,
       con.conname AS constraint_name,
       CASE con.contype
            WHEN 'p' THEN 'PRIMARY KEY'
            WHEN 'u' THEN 'UNIQUE'
            WHEN 'c' THEN 'CHECK'
            WHEN 'f' THEN 'FOREIGN KEY'
            ELSE con.contype::text
       END AS kind,
       pg_get_constraintdef(con.oid) AS definition
FROM pg_constraint con
JOIN pg_class     rel ON rel.oid = con.conrelid
JOIN pg_namespace nsp ON nsp.oid = rel.relnamespace
WHERE nsp.nspname = 'landing_page'
  AND rel.relname IN ('inbox_messages', 'outbox_messages')
ORDER BY rel.relname, con.contype, conname;



SELECT tablename, indexname, indexdef
FROM pg_indexes
WHERE schemaname = 'landing_page'
  AND tablename IN ('inbox_messages', 'outbox_messages')
ORDER BY tablename, indexname;



SELECT tc.constraint_name, tc.table_schema AS referencing_schema,
       ccu.table_schema AS referenced_schema
FROM information_schema.table_constraints tc
JOIN information_schema.constraint_column_usage ccu
     ON tc.constraint_name = ccu.constraint_name
WHERE tc.constraint_type = 'FOREIGN KEY'
  AND tc.table_schema != ccu.table_schema;






-- LANDING PAGE OUTBOX MESSAGE --
-- LANDING PAGE OUTBOX MESSAGE --
-- Total number of ingested events
SELECT COUNT(*) AS total_inbox_rows
FROM landing_page.inbox_messages;

-- Recent inbox rows (last 50), to see what’s coming in
SELECT
    id,
    event_id,
    event_type,
    source_service,
    payload,
    received_at,
    processed,
    processed_at,
    error
FROM landing_page.inbox_messages
ORDER BY received_at DESC
LIMIT 50;

-- How many have been dispatched (processed) vs still pending
SELECT
    processed,
    COUNT(*) AS count
FROM landing_page.inbox_messages
GROUP BY processed;

-- Any rows that failed dispatch (dead-letter / error set)
SELECT
    id,
    event_id,
    event_type,
    error,
    processed_at
FROM landing_page.inbox_messages
WHERE error IS NOT NULL
ORDER BY processed_at DESC
LIMIT 50;



-- LANDING PAGE OUTBOX MESSAGE --
SELECT COUNT(*) AS total_inbox_rows
FROM landing_page.inbox_messages;


SELECT table_schema, table_name
FROM information_schema.tables
WHERE table_name ILIKE '%inbox%';

-- LANDING PAGE OUTBOX MESSAGE --
SELECT
    id,
    event_id,
    event_type,
    source_service,
    payload,
    received_at,
    processed,
    processed_at,
    error
FROM landing_page.inbox_messages
ORDER BY received_at DESC
LIMIT 50;



-- AUTH-SERVICE OUTBOX MESSAGE --
-- AUTH SERVICE OUTBOX --
SELECT
    "Id",
    "EventType",
    "RoutingKey",
    "Broker",
    "Payload",
    "CreatedAt",
    "ProcessedAt",
    "RetryCount",
    "Error",
    "IsProcessed"
FROM public."OutboxMessages"
ORDER BY "CreatedAt" DESC
LIMIT 50;


SELECT
    COUNT(*)                                              AS total_rows,
    COUNT(*) FILTER (WHERE "IsProcessed" = false)         AS pending,
    COUNT(*) FILTER (WHERE "IsProcessed" = true)          AS processed,
    MIN("CreatedAt")                                      AS oldest_row,
    MAX("CreatedAt")                                      AS newest_row,
    MIN("ProcessedAt")                                    AS oldest_processed_at,
    MAX("ProcessedAt")                                    AS newest_processed_at
FROM public."OutboxMessages";




-- NOTIFICATION SERVICE OUTBOX --
-- NOTIFICATION SERVICE INBOX --
SELECT
    id,
    event_id,
    event_type,
    routing_key,
    payload,
    received_at,
    processed,
    created_at
FROM notification.inbox_messages
ORDER BY received_at DESC
LIMIT 50;






-- notification schema: every table and column --
SELECT
    table_name,
    column_name,
    data_type,
    character_maximum_length,
    is_nullable,
    column_default
FROM information_schema.columns
WHERE table_schema = 'notification'
ORDER BY table_name, ordinal_position;

-- notification schema: indexes, primary keys, unique constraints
SELECT
    t.relname          AS table_name,
    i.relname          AS index_name,
    ix.indisunique     AS is_unique,
    ix.indisprimary    AS is_primary,
    pg_get_indexdef(ix.indexrelid) AS index_definition
FROM pg_class t
JOIN pg_index ix ON t.oid = ix.indrelid
JOIN pg_class i ON i.oid = ix.indexrelid
JOIN pg_namespace n ON n.oid = t.relnamespace
WHERE n.nspname = 'notification'
ORDER BY t.relname, i.relname;

-- — notification schema: foreign keys
SELECT
    tc.table_name,
    kcu.column_name,
    ccu.table_schema AS foreign_table_schema,
    ccu.table_name   AS foreign_table_name,
    ccu.column_name  AS foreign_column_name,
    rc.delete_rule
FROM information_schema.table_constraints AS tc
JOIN information_schema.key_column_usage AS kcu
    ON tc.constraint_name = kcu.constraint_name
JOIN information_schema.constraint_column_usage AS ccu
    ON ccu.constraint_name = tc.constraint_name
JOIN information_schema.referential_constraints AS rc
    ON rc.constraint_name = tc.constraint_name
WHERE tc.constraint_type = 'FOREIGN KEY'
  AND tc.table_schema = 'notification'
ORDER BY tc.table_name, kcu.column_name;



-- — landing_page schema: every table and column --
SELECT
    table_name,
    column_name,
    data_type,
    character_maximum_length,
    is_nullable,
    column_default
FROM information_schema.columns
WHERE table_schema = 'landing_page'
ORDER BY table_name, ordinal_position;


--  — landing_page: indexes and constraints
SELECT
    t.relname          AS table_name,
    i.relname          AS index_name,
    ix.indisunique     AS is_unique,
    ix.indisprimary    AS is_primary,
    pg_get_indexdef(ix.indexrelid) AS index_definition
FROM pg_class t
JOIN pg_index ix ON t.oid = ix.indrelid
JOIN pg_class i ON i.oid = ix.indexrelid
JOIN pg_namespace n ON n.oid = t.relnamespace
WHERE n.nspname = 'landing_page'
ORDER BY t.relname, i.relname;

-- — CHECK constraints in both schemas
SELECT
    n.nspname       AS schema_name,
    t.relname       AS table_name,
    c.conname       AS constraint_name,
    pg_get_constraintdef(c.oid) AS constraint_definition
FROM pg_constraint c
JOIN pg_class t ON t.oid = c.conrelid
JOIN pg_namespace n ON n.oid = t.relnamespace
WHERE c.contype = 'c'
  AND n.nspname IN ('notification', 'landing_page')
ORDER BY n.nspname, t.relname, c.conname;



