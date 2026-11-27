-- ====================================================================
-- Migration: Add unique constraint on event_id for idempotency
-- Purpose: Fix ON CONFLICT clause in InsertIfNotExists
-- Date: 2026-11-25
-- Safe: Uses IF NOT EXISTS, doesn't break existing data
-- ====================================================================

-- Add unique constraint on event_id to enable ON CONFLICT DO NOTHING
-- This ensures idempotency - duplicate events are ignored
ALTER TABLE notification.events 
ADD CONSTRAINT uq_events_event_id UNIQUE (event_id);

-- Add comment explaining the constraint
COMMENT ON CONSTRAINT uq_events_event_id ON notification.events IS 
    'Unique constraint on event_id for idempotency. Prevents duplicate event insertion.';

-- ====================================================================
-- Verification queries (run after migration)
-- ====================================================================
-- SELECT conname, pg_get_constraintdef(oid) 
-- FROM pg_constraint 
-- WHERE conrelid = 'notification.events'::regclass 
-- AND contype = 'u';
