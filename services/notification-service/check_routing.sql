-- Check routing configuration for admin.profile.updated
SELECT 
    event_type,
    source_service,
    is_active,
    notification_type,
    priority,
    created_at,
    updated_at
FROM notification.event_routing_config
WHERE event_type = 'admin.profile.updated'
ORDER BY created_at DESC;

-- Check all routing configurations
SELECT 
    event_type,
    source_service,
    is_active,
    notification_type,
    priority
FROM notification.event_routing_config
ORDER BY event_type, source_service;

-- Check recent events for admin.profile.updated
SELECT 
    event_id,
    event_type,
    source_service,
    user_id,
    processed_at,
    created_at
FROM notification.events
WHERE event_type = 'admin.profile.updated'
ORDER BY created_at DESC
LIMIT 5;

-- Check if notifications exist for admin.profile.updated events
SELECT 
    n.id,
    n.user_id,
    n.event_type,
    n.notification_type,
    n.title,
    n.created_at,
    e.event_id,
    e.processed_at as event_processed_at
FROM notification.notifications n
LEFT JOIN notification.events e ON n.metadata->>'eventId' = e.event_id::text
WHERE n.event_type = 'admin.profile.updated'
ORDER BY n.created_at DESC
LIMIT 5;
