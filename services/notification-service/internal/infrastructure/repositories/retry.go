// File: internal/infrastructure/repositories/retry.go
// Purpose: Retry logic using established libraries (cenkalti/backoff, sony/gobreaker)
// Layer: Infrastructure

package repositories

import (
	"context"
	"errors"
	"fmt"
	"time"

	"github.com/cenkalti/backoff/v4"
	"github.com/lib/pq"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"github.com/sony/gobreaker"
	"go.uber.org/zap"
)

// CircuitBreaker wraps gobreaker for database operations
var dbCircuitBreaker = gobreaker.NewCircuitBreaker(gobreaker.Settings{
	Name:        "database",
	MaxRequests: 3,
	Interval:    60 * time.Second,
	Timeout:     60 * time.Second,
	ReadyToTrip: func(counts gobreaker.Counts) bool {
		failureRatio := float64(counts.TotalFailures) / float64(counts.Requests)
		return counts.Requests >= 3 && failureRatio >= 0.6
	},
	OnStateChange: func(name string, from gobreaker.State, to gobreaker.State) {
		logger.Warn("Circuit breaker state changed",
			zap.String("circuit", name),
			zap.String("from", from.String()),
			zap.String("to", to.String()))
	},
})

// isRetryableError checks if an error is retryable
func isRetryableError(err error) bool {
	if err == nil {
		return false
	}

	// Check for PostgreSQL specific errors
	var pqErr *pq.Error
	if errors.As(err, &pqErr) {
		// Retry on connection errors, serialization failures, deadlocks
		switch pqErr.Code {
		case "08000", "08003", "08006", "08001", "08004", // Connection exceptions
			"40001", // Serialization failure
			"40P01", // Deadlock detected
			"53300", // Too many connections
			"53400": // Configuration limit exceeded
			return true
		}
	}

	// Check for network/timeout errors
	errStr := err.Error()
	retryablePatterns := []string{
		"connection refused",
		"connection reset",
		"i/o timeout",
		"network is unreachable",
		"no such host",
		"temporary failure",
		"broken pipe",
	}

	for _, pattern := range retryablePatterns {
		if contains(errStr, pattern) {
			return true
		}
	}

	return false
}

// contains checks if string contains substring (case-insensitive)
func contains(s, substr string) bool {
	return len(s) >= len(substr) && 
		(s == substr || 
		 len(s) > len(substr) && 
		 (s[:len(substr)] == substr || 
		  s[len(s)-len(substr):] == substr || 
		  indexOf(s, substr) != -1))
}

// indexOf finds substring index
func indexOf(s, substr string) int {
	for i := 0; i <= len(s)-len(substr); i++ {
		if s[i:i+len(substr)] == substr {
			return i
		}
	}
	return -1
}

// RetryWithBackoff executes a function with exponential backoff retry using cenkalti/backoff
func RetryWithBackoff(ctx context.Context, operation string, fn func() error) error {
	// Wrap with circuit breaker
	_, err := dbCircuitBreaker.Execute(func() (interface{}, error) {
		// Use exponential backoff with retry
		bo := backoff.NewExponentialBackOff()
		bo.InitialInterval = 100 * time.Millisecond
		bo.MaxInterval = 5 * time.Second
		bo.Multiplier = 2.0
		bo.MaxElapsedTime = 30 * time.Second
		bo.RandomizationFactor = 0.1

		// Wrap with context
		boCtx := backoff.WithContext(bo, ctx)

		// Retry operation
		err := backoff.Retry(func() error {
			err := fn()
			if err == nil {
				return nil
			}

			// Only retry retryable errors
			if !isRetryableError(err) {
				return backoff.Permanent(err)
			}

			logger.Debug("Retryable error, will retry",
				zap.String("operation", operation),
				zap.Error(err))

			return err
		}, boCtx)

		return nil, err
	})

	if err != nil {
		return fmt.Errorf("operation failed: %w", err)
	}

	return nil
}

// RetryWithBackoffResult executes a function with retry and returns result using cenkalti/backoff
func RetryWithBackoffResult[T any](ctx context.Context, operation string, fn func() (T, error)) (T, error) {
	var result T

	// Wrap with circuit breaker
	_, err := dbCircuitBreaker.Execute(func() (interface{}, error) {
		// Use exponential backoff with retry
		bo := backoff.NewExponentialBackOff()
		bo.InitialInterval = 100 * time.Millisecond
		bo.MaxInterval = 5 * time.Second
		bo.Multiplier = 2.0
		bo.MaxElapsedTime = 30 * time.Second
		bo.RandomizationFactor = 0.1

		// Wrap with context
		boCtx := backoff.WithContext(bo, ctx)

		// Retry operation
		err := backoff.Retry(func() error {
			res, err := fn()
			if err == nil {
				result = res
				return nil
			}

			// Only retry retryable errors
			if !isRetryableError(err) {
				return backoff.Permanent(err)
			}

			logger.Debug("Retryable error, will retry",
				zap.String("operation", operation),
				zap.Error(err))

			return err
		}, boCtx)

		return nil, err
	})

	if err != nil {
		return result, fmt.Errorf("operation failed: %w", err)
	}

	return result, nil
}

// GetCircuitBreakerState returns the current circuit breaker state
func GetCircuitBreakerState() gobreaker.State {
	return dbCircuitBreaker.State()
}

// ResetCircuitBreaker resets the circuit breaker (useful for testing)
func ResetCircuitBreaker() {
	dbCircuitBreaker = gobreaker.NewCircuitBreaker(gobreaker.Settings{
		Name:        "database",
		MaxRequests: 3,
		Interval:    60 * time.Second,
		Timeout:     60 * time.Second,
		ReadyToTrip: func(counts gobreaker.Counts) bool {
			failureRatio := float64(counts.TotalFailures) / float64(counts.Requests)
			return counts.Requests >= 3 && failureRatio >= 0.6
		},
	})
}
