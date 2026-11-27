-- Check outbox messages for admin.test events
SELECT id, event_type, routing_key, created_at, is_processed 
FROM landing_page.outbox_messages 
WHERE event_type = 'admin.test' 
ORDER BY created_at DESC 
LIMIT 5;
