-- File: migrations/009_add_blog_engagement_routing.sql
-- Purpose: Routing configs for blog-service engagement events (S27 in-app notifications).
-- Event types match what BlogService emits via OutboxEmitter.

INSERT INTO notification.event_routing_config
    (source_service, event_type, event_version, notification_type, priority,
     title_template, message_template, short_message_template,
     action_template, metadata_mapping, condition_expression,
     rate_limit_per_user, rate_limit_per_service, delivery_channels,
     require_confirmation, default_expires_days, default_auto_delete_days,
     is_active, is_deprecated, description, example_payload,
     created_at, updated_at, created_by)
VALUES
    ('blog-service', 'blog.comment.created', '1.0', 'engagement', 'normal',
     'New comment on your post',
     'Someone commented on your blog post.',
     'New comment',
     '{}', '{}', NULL,
     0, 0, '["in_app"]',
     false, 30, 90,
     true, false,
     'In-app notification when a user comments on the recipient''s published post.',
     '{"commentId":"uuid","postId":"uuid","commenterId":"uuid","parentId":null}',
     now(), now(), 'system'),

    ('blog-service', 'blog.post.reaction', '1.0', 'engagement', 'low',
     'New reaction on your post',
     'Someone reacted to your blog post.',
     'New reaction',
     '{}', '{}', NULL,
     0, 0, '["in_app"]',
     false, 30, 90,
     true, false,
     'In-app notification when a user likes/dislikes the recipient''s post.',
     '{"postId":"uuid","reactorId":"uuid","type":"like"}',
     now(), now(), 'system'),

    ('blog-service', 'blog.user.followed', '1.0', 'engagement', 'normal',
     'New follower',
     'Someone started following you on the blog.',
     'New follower',
     '{}', '{}', NULL,
     0, 0, '["in_app"]',
     false, 30, 90,
     true, false,
     'In-app notification when a user follows the recipient.',
     '{"followerId":"uuid","followeeId":"uuid"}',
     now(), now(), 'system')
ON CONFLICT DO NOTHING;
