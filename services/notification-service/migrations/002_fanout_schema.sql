-- ====================================================================
-- Migration: Add consumer tracking for outbox fan-out
-- Purpose: Enable multiple consumers to track their own processed state
-- Date: 2026-11-24
-- Safe: Uses IF NOT EXISTS, doesn't modify existing tables
-- ====================================================================

-- Create consumer tracking table for fan-out
CREATE TABLE IF NOT EXISTS notification.outbox_message_consumers (
    outbox_message_id  uuid        NOT NULL,
    consumer_id        varchar(50) NOT NULL,
    processed_at       timestamptz,
    error              text,
    created_at         timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (outbox_message_id, consumer_id)
);

-- Index for pending queries (partial index for unprocessed only)
CREATE INDEX IF NOT EXISTS ix_outbox_consumers_pending
    ON notification.outbox_message_consumers (consumer_id, processed_at)
    WHERE processed_at IS NULL;

-- Foreign key constraint to outbox_messages
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint 
        WHERE conname = 'fk_outbox_message_consumers_outbox'
    ) THEN
        ALTER TABLE notification.outbox_message_consumers
            ADD CONSTRAINT fk_outbox_message_consumers_outbox
            FOREIGN KEY (outbox_message_id)
            REFERENCES notification.outbox_messages(id)
            ON DELETE CASCADE;
    END IF;
END $$;

-- Add comment for documentation
COMMENT ON TABLE notification.outbox_message_consumers IS 
    'Tracks per-consumer processed state for outbox messages. Enables fan-out to multiple consumers.';

COMMENT ON COLUMN notification.outbox_message_consumers.outbox_message_id IS 
    'References notification.outbox_messages.id';

COMMENT ON COLUMN notification.outbox_message_consumers.consumer_id IS 
    'Consumer identifier (e.g., landing-page-service, blog-service)';

COMMENT ON COLUMN notification.outbox_message_consumers.processed_at IS 
    'NULL means consumer has not processed this message. Non-NULL means processed.';

COMMENT ON COLUMN notification.outbox_message_consumers.error IS 
    'Last error message if processing failed';

-- ====================================================================
-- Verification queries (run after migration)
-- ====================================================================
-- SELECT * FROM notification.outbox_message_consumers LIMIT 5;
-- SELECT COUNT(*) FROM notification.outbox_message_consumers;
-- EXPLAIN SELECT * FROM notification.outbox_message_consumers 
-- WHERE consumer_id = 'test' AND processed_at IS NULL;
