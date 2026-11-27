// File: internal/infrastructure/cache/redis.go
package cache

import (
	"context"
	"crypto/tls"
	"fmt"
	"time"

	"github.com/google/uuid"
	"github.com/redis/go-redis/v9"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

type RedisClient struct {
	client *redis.Client
	config *config.RedisConfig
}

func NewRedisClient(cfg *config.RedisConfig, logInstance *zap.Logger) (*RedisClient, error) {
	client := redis.NewClient(&redis.Options{
		Addr:      cfg.Addr(),
		Password:  cfg.Password,
		DB:        cfg.DB,
		TLSConfig: &tls.Config{
			MinVersion: tls.VersionTLS12,
		},
	})

	ctx, cancel := context.WithTimeout(context.Background(), 5*time.Second)
	defer cancel()

	if err := client.Ping(ctx).Err(); err != nil {
		return nil, fmt.Errorf("redis backend connection failed (verify TLS/Credentials): %w", err)
	}

	logger.Info("In-memory database node pool configurations initialized safely",
		zap.String("host", cfg.Host),
		zap.String("port", cfg.Port),
		zap.Int("db", cfg.DB),
	)

	return &RedisClient{
		client: client,
		config: cfg,
	}, nil
}

// Ping allows health checks to verify connectivity
func (r *RedisClient) Ping(ctx context.Context) error {
	return r.client.Ping(ctx).Err()
}

func (r *RedisClient) Close() error {
	return r.client.Close()
}

func (r *RedisClient) Get(ctx context.Context, key string) (string, error) {
	return r.client.Get(ctx, key).Result()
}

func (r *RedisClient) Set(ctx context.Context, key string, value interface{}, ttl time.Duration) error {
	return r.client.Set(ctx, key, value, ttl).Err()
}

func (r *RedisClient) Delete(ctx context.Context, key string) error {
	return r.client.Del(ctx, key).Err()
}

func (r *RedisClient) Exists(ctx context.Context, key string) (bool, error) {
	result, err := r.client.Exists(ctx, key).Result()
	if err != nil {
		return false, err
	}
	return result > 0, nil
}

// SetNX sets a key only if it does not already exist (atomic operation)
// Returns true if the key was set, false if it already existed
// Used for idempotency to prevent duplicate event processing
func (r *RedisClient) SetNX(ctx context.Context, key string, value interface{}, ttl time.Duration) (bool, error) {
	return r.client.SetNX(ctx, key, value, ttl).Result()
}

// Client exposes the raw underlying go-redis client to downstream infrastructure and application tools
func (r *RedisClient) Client() *redis.Client {
	return r.client
}

// GetClient exposes the underlying concrete *redis.Client instance handle safely.
// This matches the instantiation signature used during the RateLimiter bootstrap in main.go.
func (r *RedisClient) GetClient() *redis.Client {
	if r == nil {
		return nil
	}
	return r.client
}



// RemoveFromInbox evicts a specific expired notification payload from a user's cached inbox list
func (c *RedisClient) RemoveFromInbox(ctx context.Context, userID uuid.UUID, notificationID uuid.UUID) error {
	// Adjust "inbox:" to match your exact Redis cache key template naming scheme if different
	cacheKey := "inbox:" + userID.String()
	
	// Evicts the specific notification ID from the set/hash layout
	err := c.client.HDel(ctx, cacheKey, notificationID.String()).Err()
	if err != nil {
		return err
	}
	return nil
}


// NewTestRedisClient initializes a local, non-TLS Redis Client strictly for unit testing environments.
// This allows miniredis instances to connect seamlessly without breaking on production TLS checks.
func NewTestRedisClient(addr string) *RedisClient {
	client := redis.NewClient(&redis.Options{
		Addr: addr,
	})
	return &RedisClient{
		client: client,
		config: &config.RedisConfig{
			Host: "127.0.0.1",
			Port: "6379",
		},
	}
}