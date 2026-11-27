// File: internal/application/services/rate_limiter.go
// File: internal/application/services/rate_limiter.go
package services

import (
	"context"
	"fmt"
	"time"

	"github.com/google/uuid"
	"github.com/redis/go-redis/v9"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/cache"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

type RateLimiter struct {
	redisClient *cache.RedisClient
}

func NewRateLimiter(redisClient *cache.RedisClient) *RateLimiter {
	return &RateLimiter{
		redisClient: redisClient,
	}
}

// CheckLimit checks if a rate limit has been exceeded using a Sliding Window Counter strategy via a Redis Pipeline
func (r *RateLimiter) CheckLimit(ctx context.Context, scope, key string, limit int) (bool, error) {
	if limit <= 0 {
		return true, nil
	}

	now := time.Now().UTC()
	nowUnixNano := now.UnixNano()
	clearBeforeNano := now.Add(-1 * time.Minute).UnixNano()

	redisKey := fmt.Sprintf("ratelimit:%s:%s", scope, key)
	client := r.redisClient.Client()

	// Atomic operations using pipeline to manage the sliding window logs
	pipe := client.TxPipeline()

	// Remove old entries outside the 1-minute sliding window
	pipe.ZRemRangeByScore(ctx, redisKey, "0", fmt.Sprintf("%d", clearBeforeNano))

	// Count elements remaining within this sliding interval
	pipe.ZCard(ctx, redisKey)

	// Add current request signature to log pool
	pipe.ZAdd(ctx, redisKey, redis.Z{
		Score:  float64(nowUnixNano),
		Member: uuid.NewString(),
	})

	// Reset TTL to clear inactive logs automatically
	pipe.Expire(ctx, redisKey, 65*time.Second)

	cmds, err := pipe.Exec(ctx)
	if err != nil {
		// FAIL CLOSED: Block requests when Redis is unavailable to prevent abuse
		logger.Error("Rate limit evaluation failed - failing closed",
			zap.String("scope", scope),
			zap.String("key", key),
			zap.Error(err))
		return false, fmt.Errorf("rate limiter unavailable: %w", err)
	}

	// Extract count from ZCard (second command in pipeline)
	totalRequests, ok := cmds[1].(*redis.IntCmd)
	if !ok {
		return true, nil
	}

	count, _ := totalRequests.Result()
	if count >= int64(limit) {
		logger.Debug("Sliding window rate limit exceeded",
			zap.String("scope", scope),
			zap.String("key", key),
			zap.Int64("count", count),
			zap.Int("limit", limit))
		return false, nil
	}

	return true, nil
}

func (r *RateLimiter) CheckUserLimit(ctx context.Context, userID string, limit int) (bool, error) {
	return r.CheckLimit(ctx, "user", userID, limit)
}

func (r *RateLimiter) CheckServiceLimit(ctx context.Context, sourceService, eventType string, limit int) (bool, error) {
	key := fmt.Sprintf("%s:%s", sourceService, eventType)
	return r.CheckLimit(ctx, "service", key, limit)
}
