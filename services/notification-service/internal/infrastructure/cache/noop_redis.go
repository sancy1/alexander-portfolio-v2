// File: internal/infrastructure/cache/noop_redis.go
package cache

import (
	"context"
	"errors"
	"time"

	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
)

// NoOpRedisInbox implements RedisInboxInterface with no operations
// Used when Redis is unavailable to prevent service failure
type NoOpRedisInbox struct{}

func (n *NoOpRedisInbox) AddToInbox(ctx context.Context, notification *entities.Notification) error {
	return nil
}

func (n *NoOpRedisInbox) GetInbox(ctx context.Context, userID uuid.UUID, limit int64) ([]*entities.Notification, error) {
	return []*entities.Notification{}, nil
}

func (n *NoOpRedisInbox) IncrementUnreadCount(ctx context.Context, userID uuid.UUID) error {
	return nil
}

func (n *NoOpRedisInbox) GetUnreadCount(ctx context.Context, userID uuid.UUID) (int64, error) {
	return 0, errors.New("redis unavailable")
}

func (n *NoOpRedisInbox) ResetUnreadCount(ctx context.Context, userID uuid.UUID) error {
	return nil
}

func (n *NoOpRedisInbox) SetNX(ctx context.Context, key string, value interface{}, ttl time.Duration) (bool, error) {
	return true, nil // Always return true (allow processing) when Redis is unavailable
}

// RemoveFromInbox is a no-op placeholder method to satisfy the cleanup worker interface layout contracts
func (n *NoOpRedisInbox) RemoveFromInbox(ctx context.Context, userID uuid.UUID, notificationID uuid.UUID) error {
	// Silently return nil to satisfy fallback strategy invariants
	return nil
}

func (n *NoOpRedisInbox) DecrementUnreadCount(context.Context, uuid.UUID) error         { return nil }
func (n *NoOpRedisInbox) MarkAsReadInCache(context.Context, uuid.UUID, uuid.UUID) error { return nil }
func (n *NoOpRedisInbox) BulkRemoveFromInbox(context.Context, uuid.UUID, []uuid.UUID) error {
	return nil
}
func (n *NoOpRedisInbox) BulkMarkAsReadInCache(context.Context, uuid.UUID, []uuid.UUID) error {
	return nil
}
