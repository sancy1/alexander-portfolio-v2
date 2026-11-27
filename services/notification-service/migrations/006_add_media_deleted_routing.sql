-- Add routing configuration for media.deleted event
INSERT INTO notification.event_routing_config (
    id,
    source_service,
    event_type,
    event_version,
    notification_type,
    priority,
    title_template,
    message_template,
    is_active,
    created_at,
    updated_at
) VALUES (
    gen_random_uuid(),
    'landing-page-service',
    'media.deleted',
    '1.0',
    'media_delete',
    'high',
    'Media Deleted',
    'A media asset has been deleted from the landing page',
    true,
    NOW(),
    NOW()
) ON CONFLICT (source_service, event_type, event_version) DO NOTHING;
