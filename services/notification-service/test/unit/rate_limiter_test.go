// File: test/unit/rate_limiter_test.go
package unit

import (
	"context"
	"testing"

	"github.com/alicebob/miniredis/v2"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/services"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/cache"
)

func setupTestRateLimiter(t *testing.T) (*services.RateLimiter, *miniredis.Miniredis) {
	mr, err := miniredis.Run()
	if err != nil {
		t.Fatalf("Failed to start miniredis: %v", err)
	}

	// Use our clean local test constructor to skip TLS restrictions and map miniredis directly
	cacheClient := cache.NewTestRedisClient(mr.Addr())
	rateLimiter := services.NewRateLimiter(cacheClient)
	
	return rateLimiter, mr
}

func TestRateLimiter_CheckLimit(t *testing.T) {
	t.Run("no limit configured", func(t *testing.T) {
		rateLimiter, mr := setupTestRateLimiter(t)
		defer mr.Close()

		// Fixed signature mismatch parameter counts down from 5 to 4 elements
		allowed, err := rateLimiter.CheckLimit(context.Background(), "test", "key", 0)
		if err != nil {
			t.Errorf("Expected no error, got %v", err)
		}
		if !allowed {
			t.Errorf("Expected allowed=true when limit=0")
		}
	})

	t.Run("limit enforcement", func(t *testing.T) {
		rateLimiter, mr := setupTestRateLimiter(t)
		defer mr.Close()

		limit := 5
		key := "test-user"

		// First 5 requests should be allowed
		for i := 0; i < limit; i++ {
			allowed, err := rateLimiter.CheckUserLimit(context.Background(), key, limit)
			if err != nil {
				t.Errorf("Request %d: unexpected error: %v", i+1, err)
			}
			if !allowed {
				t.Errorf("Request %d: expected allowed=true, got false", i+1)
			}
		}

		// 6th request should be denied
		allowed, err := rateLimiter.CheckUserLimit(context.Background(), key, limit)
		if err != nil {
			t.Errorf("Unexpected error: %v", err)
		}
		if allowed {
			t.Errorf("Expected allowed=false after limit exceeded")
		}
	})

	t.Run("different keys have independent limits", func(t *testing.T) {
		rateLimiter, mr := setupTestRateLimiter(t)
		defer mr.Close()

		limit := 3

		// Exhaust limit for user1
		for i := 0; i < limit; i++ {
			allowed, _ := rateLimiter.CheckUserLimit(context.Background(), "user1", limit)
			if !allowed {
				t.Errorf("Request %d for user1 should be allowed", i+1)
			}
		}

		// user2 should still be allowed
		allowed, err := rateLimiter.CheckUserLimit(context.Background(), "user2", limit)
		if err != nil {
			t.Errorf("Unexpected error: %v", err)
		}
		if !allowed {
			t.Errorf("user2 should be allowed independently")
		}
	})
}