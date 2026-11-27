-- Insert a test notification directly into the outbox
INSERT INTO landing_page.outbox_messages (
    id,
    event_id,
    event_type,
    routing_key,
    payload,
    is_processed,
    created_at,
    processed_at
) VALUES (
    gen_random_uuid(),
    gen_random_uuid(),
    'test.notification',
    'test.notification',
    '{"userId":"11adabcd-664f-4c08-94f2-400b603d4bef","userType":"admin","eventType":"test.notification","message":"Test notification with event storage","sourceService":"landing-page-service"}',
    false,
    NOW(),
    NULL
);

-- Verify the insert
SELECT * FROM landing_page.outbox_messages 
WHERE event_type = 'test.notification' 
ORDER BY created_at DESC 
LIMIT 1;
