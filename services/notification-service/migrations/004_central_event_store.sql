-- ====================================================================
-- Migration: Add central event store for all service events
-- Purpose: Store raw events from all services for query API
-- Date: 2026-11-25
-- Safe: Uses IF NOT EXISTS, doesn't modify existing tables
-- ====================================================================

-- Create central events table for storing all service events
CREATE TABLE IF NOT EXISTS notification.events (
    id              uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    event_id        uuid        NOT NULL,  -- Original event ID from source service
    event_type      varchar(255) NOT NULL,
    source_service  varchar(100) NOT NULL,
    user_id         uuid,       -- Optional: user associated with event
    user_type       varchar(50), -- Optional: user type (admin, social_user, etc.)
    payload         jsonb       NOT NULL,  -- Full event payload
    metadata        jsonb,      -- Additional metadata
    processed_at    timestamptz, -- When event was processed into notification
    created_at      timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Indexes for efficient querying
CREATE INDEX IF NOT EXISTS ix_events_event_id ON notification.events(event_id);
CREATE INDEX IF NOT EXISTS ix_events_event_type ON notification.events(event_type);
CREATE INDEX IF NOT EXISTS ix_events_source_service ON notification.events(source_service);
CREATE INDEX IF NOT EXISTS ix_events_user_id ON notification.events(user_id) WHERE user_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_events_created_at ON notification.events(created_at DESC);
CREATE INDEX IF NOT EXISTS ix_events_processed_at ON notification.events(processed_at) WHERE processed_at IS NULL;

-- Composite index for common query patterns
CREATE INDEX IF NOT EXISTS ix_events_source_type ON notification.events(source_service, event_type);
CREATE INDEX IF NOT EXISTS ix_events_user_type ON notification.events(user_id, event_type) WHERE user_id IS NOT NULL;

-- Add comments for documentation
COMMENT ON TABLE notification.events IS 
    'Central event store for all service events. Enables cross-service event querying.';

COMMENT ON COLUMN notification.events.event_id IS 
    'Original event ID from source service (for idempotency)';

COMMENT ON COLUMN notification.events.source_service IS 
    'Service that emitted this event (auth-service, landing-page-service, etc.)';

COMMENT ON COLUMN notification.events.payload IS 
    'Full event payload as JSON';

COMMENT ON COLUMN notification.events.processed_at IS 
    'When this event was processed into a notification. NULL means not yet processed.';

-- ====================================================================
-- Verification queries (run after migration)
-- ====================================================================
-- SELECT * FROM notification.events LIMIT 5;
-- SELECT COUNT(*) FROM notification.events;
-- EXPLAIN SELECT * FROM notification.events WHERE source_service = 'auth-service';
