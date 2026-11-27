-- Add performance indexes for events table
-- This improves query performance for common access patterns

-- Index for user_id queries (most common)
CREATE INDEX IF NOT EXISTS idx_events_user_id_created_at 
ON notification.events(user_id, created_at DESC);

-- Index for source_service queries
CREATE INDEX IF NOT EXISTS idx_events_source_service_created_at 
ON notification.events(source_service, created_at DESC);

-- Index for event_type queries
CREATE INDEX IF NOT EXISTS idx_events_event_type_created_at 
ON notification.events(event_type, created_at DESC);

-- Index for processed_at queries (for unprocessed events)
CREATE INDEX IF NOT EXISTS idx_events_processed_at_created_at 
ON notification.events(processed_at, created_at ASC) 
WHERE processed_at IS NULL;

-- Index for event_id lookups (unique constraint already exists, but this helps)
CREATE INDEX IF NOT EXISTS idx_events_event_id 
ON notification.events(event_id);

-- Composite index for common filter combinations
CREATE INDEX IF NOT EXISTS idx_events_user_source_created 
ON notification.events(user_id, source_service, created_at DESC);

-- Analyze table to update statistics
ANALYZE notification.events;

-- Add comment explaining the indexes
COMMENT ON INDEX notification.idx_events_user_id_created_at IS 'Optimizes user-specific event queries with pagination';
COMMENT ON INDEX notification.idx_events_source_service_created_at IS 'Optimizes source service event queries';
COMMENT ON INDEX notification.idx_events_event_type_created_at IS 'Optimizes event type filtering';
COMMENT ON INDEX notification.idx_events_processed_at_created_at IS 'Optimizes unprocessed event queries for workers';
