-- Migration: Add consumer tracking to landing_page.outbox_messages for fan-out pattern
-- This enables multiple consumers to independently track their processing state

-- Create consumer tracking table
CREATE TABLE IF NOT EXISTS landing_page.outbox_message_consumers (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    outbox_message_id UUID NOT NULL REFERENCES landing_page.outbox_messages(id) ON DELETE CASCADE,
    consumer_id VARCHAR(100) NOT NULL,
    processed_at TIMESTAMP WITH TIME ZONE,
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW(),
    UNIQUE(outbox_message_id, consumer_id)
);

-- Add index for consumer queries
CREATE INDEX IF NOT EXISTS idx_outbox_consumers_consumer_id 
ON landing_page.outbox_message_consumers(consumer_id);

CREATE INDEX IF NOT EXISTS idx_outbox_consumers_message_id 
ON landing_page.outbox_message_consumers(outbox_message_id);

-- Add comment
COMMENT ON TABLE landing_page.outbox_message_consumers IS 'Tracks processing state for each consumer of outbox messages';
COMMENT ON COLUMN landing_page.outbox_message_consumers.consumer_id IS 'Identifier for the consuming service (e.g., notification-service, landing-page-service)';
COMMENT ON COLUMN landing_page.outbox_message_consumers.processed_at IS 'Timestamp when this consumer processed the message';
