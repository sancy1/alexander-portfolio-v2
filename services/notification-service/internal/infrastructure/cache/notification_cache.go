// File: internal/infrastructure/cache/notification_cache.go
// File: internal/infrastructure/cache/notification_cache.go
package cache

import (
	"context"
	"encoding/json"
	"fmt"
	"time"

	"github.com/google/uuid"
	"github.com/redis/go-redis/v9"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
)

type NotificationCache struct {
	client *redis.Client
	ttl    time.Duration
}

func NewNotificationCache(client *redis.Client) *NotificationCache {
	return &NotificationCache{
		client: client,
		ttl:    7 * 24 * time.Hour,
	}
}

// AddToInbox adds a notification to user's Redis inbox (Sorted Set)
func (c *NotificationCache) AddToInbox(ctx context.Context, notification *entities.Notification) error {
	key := fmt.Sprintf("user:inbox:%s", notification.UserID.String())
	data, err := json.Marshal(notification)
	if err != nil {
		return fmt.Errorf("failed to marshal notification: %w", err)
	}
	score := float64(notification.CreatedAt.UnixNano())
	err = c.client.ZAdd(ctx, key, redis.Z{Score: score, Member: string(data)}).Err()
	if err != nil {
		return fmt.Errorf("failed to add to inbox: %w", err)
	}
	_ = c.client.ZRemRangeByRank(ctx, key, 0, -101).Err()
	_ = c.client.Expire(ctx, key, c.ttl).Err()
	return nil
}

// GetInbox retrieves recent notifications from user's Redis inbox
func (c *NotificationCache) GetInbox(ctx context.Context, userID uuid.UUID, limit int64) ([]*entities.Notification, error) {
	key := fmt.Sprintf("user:inbox:%s", userID.String())
	results, err := c.client.ZRevRange(ctx, key, 0, limit-1).Result()
	if err != nil {
		if err == redis.Nil {
			return []*entities.Notification{}, nil
		}
		return nil, err
	}
	var notifications []*entities.Notification
	for _, result := range results {
		var n entities.Notification
		if err := json.Unmarshal([]byte(result), &n); err == nil {
			notifications = append(notifications, &n)
		}
	}
	return notifications, nil
}

// BulkMarkAsReadInCache updates multiple notifications as read
func (c *NotificationCache) BulkMarkAsReadInCache(ctx context.Context, userID uuid.UUID, notificationIDs []uuid.UUID) error {
	for _, id := range notificationIDs {
		if err := c.MarkAsReadInCache(ctx, userID, id); err != nil {
			return err
		}
	}
	return nil
}

// BulkRemoveFromInbox removes multiple notifications
func (c *NotificationCache) BulkRemoveFromInbox(ctx context.Context, userID uuid.UUID, notificationIDs []uuid.UUID) error {
	for _, id := range notificationIDs {
		if err := c.RemoveFromInbox(ctx, userID, id); err != nil {
			return err
		}
	}
	return nil
}

func (c *NotificationCache) MarkAsReadInCache(ctx context.Context, userID uuid.UUID, notificationID uuid.UUID) error {
	inboxKey := fmt.Sprintf("user:inbox:%s", userID.String())
	results, _ := c.client.ZRange(ctx, inboxKey, 0, -1).Result()
	for _, result := range results {
		var n entities.Notification
		if json.Unmarshal([]byte(result), &n) == nil && n.ID == notificationID {
			n.IsRead = true
			now := time.Now().UTC()
			n.ReadAt = &now
			newData, _ := json.Marshal(n)
			c.client.ZRem(ctx, inboxKey, result)
			c.client.ZAdd(ctx, inboxKey, redis.Z{Score: float64(n.CreatedAt.UnixNano()), Member: string(newData)})
			c.client.Decr(ctx, fmt.Sprintf("user:unread:%s", userID.String()))
			break
		}
	}
	return nil
}

func (c *NotificationCache) RemoveFromInbox(ctx context.Context, userID uuid.UUID, notificationID uuid.UUID) error {
	key := fmt.Sprintf("user:inbox:%s", userID.String())
	results, _ := c.client.ZRange(ctx, key, 0, -1).Result()
	for _, result := range results {
		var n entities.Notification
		if json.Unmarshal([]byte(result), &n) == nil && n.ID == notificationID {
			return c.client.ZRem(ctx, key, result).Err()
		}
	}
	return nil
}

func (c *NotificationCache) IncrementUnreadCount(ctx context.Context, userID uuid.UUID) error {
	key := fmt.Sprintf("user:unread:%s", userID.String())
	err := c.client.Incr(ctx, key).Err()
	_ = c.client.Expire(ctx, key, c.ttl).Err()
	return err
}

func (c *NotificationCache) GetUnreadCount(ctx context.Context, userID uuid.UUID) (int64, error) {
	if c == nil || c.client == nil {
		return 0, fmt.Errorf("redis client unavailable")
	}
	key := fmt.Sprintf("user:unread:%s", userID.String())
	count, err := c.client.Get(ctx, key).Int64()
	if err == redis.Nil {
		return 0, nil
	}
	return count, err
}

func (c *NotificationCache) DecrementUnreadCount(ctx context.Context, userID uuid.UUID) error {
	key := fmt.Sprintf("user:unread:%s", userID.String())
	return c.client.Decr(ctx, key).Err()
}

func (c *NotificationCache) ResetUnreadCount(ctx context.Context, userID uuid.UUID) error {
	key := fmt.Sprintf("user:unread:%s", userID.String())
	return c.client.Set(ctx, key, 0, c.ttl).Err()
}

func (c *NotificationCache) SetNX(ctx context.Context, key string, value interface{}, ttl time.Duration) (bool, error) {
	return c.client.SetNX(ctx, key, value, ttl).Result()
}

// Delete removes a key (used to release idempotency claims on processing failure).
func (c *NotificationCache) Delete(ctx context.Context, key string) error {
	return c.client.Del(ctx, key).Err()
}
