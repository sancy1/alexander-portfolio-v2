-- Migration: Add is_relay column to outbox_messages for event relay tracking
-- This enables notification-service to relay events from other services

ALTER TABLE notification.outbox_messages
ADD COLUMN IF NOT EXISTS is_relay BOOLEAN NOT NULL DEFAULT FALSE;

-- Add index for relay queries (optional, for performance)
CREATE INDEX IF NOT EXISTS idx_outbox_messages_is_relay 
ON notification.outbox_messages(is_relay) 
WHERE is_relay = FALSE;

-- Comment on the column
COMMENT ON COLUMN notification.outbox_messages.is_relay IS 'Indicates if this message was relayed from another service';
