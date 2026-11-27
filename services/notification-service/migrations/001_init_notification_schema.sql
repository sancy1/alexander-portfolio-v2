-- -- ====================================================================
-- -- Notification Service Database Schema
-- -- Only creates missing tables; existing tables are preserved
-- -- ====================================================================

-- -- ====================================================================
-- -- 📬 INBOX MESSAGES - Idempotent event ingestion from auth-service
-- -- ====================================================================
-- -- Stores events polled from auth-service outbox for deduplication
-- -- and idempotency enforcement. Events are identified by event_id (unique).
-- -- The processed flag tracks whether the event has been converted to a notification.

-- CREATE TABLE IF NOT EXISTS inbox_messages (
--     id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
--     event_id UUID NOT NULL UNIQUE,
--     event_type VARCHAR(255) NOT NULL,
--     routing_key VARCHAR(255) NOT NULL,
--     payload JSONB NOT NULL,
--     received_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
--     processed BOOLEAN DEFAULT FALSE,
--     created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
-- );

-- -- Create indexes separately (PostgreSQL syntax)
-- CREATE INDEX IF NOT EXISTS idx_inbox_event_id ON inbox_messages(event_id);
-- CREATE INDEX IF NOT EXISTS idx_inbox_processed ON inbox_messages(processed);
-- CREATE INDEX IF NOT EXISTS idx_inbox_created_at ON inbox_messages(created_at);

-- -- ====================================================================
-- -- Schema initialization complete
-- -- ====================================================================