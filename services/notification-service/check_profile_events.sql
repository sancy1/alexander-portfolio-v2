-- Check recent admin.profile.updated events and their processing status
SELECT 
    e.event_id,
    e.event_type,
    e.source_service,
    e.user_id,
    e.processed_at,
    e.created_at,
    CASE 
        WHEN n.id IS NOT NULL THEN 'NOTIFICATION_CREATED'
        ELSE 'NO_NOTIFICATION'
    END as notification_status,
    n.id as notification_id,
    n.notification_type,
    n.title,
    n.created_at as notification_created_at
FROM notification.events e
LEFT JOIN notification.notifications n ON n.metadata->>'eventId' = e.event_id::text
WHERE e.event_type = 'admin.profile.updated'
ORDER BY e.created_at DESC
LIMIT 10;

-- Check if there are any notifications with account_update type
SELECT 
    id,
    user_id,
    event_type,
    notification_type,
    title,
    message,
    created_at
FROM notification.notifications
WHERE notification_type = 'account_update'
ORDER BY created_at DESC
LIMIT 10;

-- Check user preferences for the admin user
SELECT 
    user_id,
    muted_services,
    muted_notification_types,
    quiet_hours_enabled,
    quiet_hours_start,
    quiet_hours_end
FROM notification.user_preferences
WHERE user_id = '11adabcd-664f-4c08-94f2-400b603d4bef';
