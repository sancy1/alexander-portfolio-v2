// File: internal/infrastructure/cache/idempotency_cache.go
package cache

import (
	"context"
	"fmt"
	"time"
)

// IdempotencyCache handles idempotency key storage using Redis
type IdempotencyCache struct {
	redis *RedisClient
	ttl   time.Duration
}

// NewIdempotencyCache creates a new idempotency cache instance
func NewIdempotencyCache(redis *RedisClient, ttl time.Duration) *IdempotencyCache {
	return &IdempotencyCache{
		redis: redis,
		ttl:   ttl,
	}
}

// Exists checks if an event has already been processed
func (c *IdempotencyCache) Exists(ctx context.Context, eventID string) (bool, error) {
	key := c.makeKey(eventID)
	return c.redis.Exists(ctx, key)
}

// Store marks an event as processed (atomic set-if-not-exists)
// Returns true if the key was stored (first time), false if it already existed
func (c *IdempotencyCache) Store(ctx context.Context, eventID string) (bool, error) {
	key := c.makeKey(eventID)
	return c.redis.SetNX(ctx, key, "1", c.ttl)
}

// makeKey creates the Redis key for an event
func (c *IdempotencyCache) makeKey(eventID string) string {
	return fmt.Sprintf("event:processed:%s", eventID)
}