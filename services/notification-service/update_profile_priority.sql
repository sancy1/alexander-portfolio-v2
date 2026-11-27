-- Update admin.profile.updated to have normal priority so it appears at the top
UPDATE notification.event_routing_config
SET priority = 'normal'
WHERE event_type = 'admin.profile.updated'
  AND source_service = 'auth-service';

-- Verify the update
SELECT 
    event_type,
    source_service,
    priority,
    notification_type,
    is_active
FROM notification.event_routing_config
WHERE event_type = 'admin.profile.updated'
  AND source_service = 'auth-service';
