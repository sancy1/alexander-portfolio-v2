// File: internal/application/workers/cleanup_worker.go
package workers

import (
	"context"
	"time"

	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// ExpiredNotificationItem represents lightweight metadata required for batch cleanup operations.
type ExpiredNotificationItem struct {
	ID     uuid.UUID `db:"id"`
	UserID uuid.UUID `db:"user_id"`
}

// NotificationRepositoryForCleanup defines notification operations for cleanup
type NotificationRepositoryForCleanup interface {
	SoftDelete(ctx context.Context, id, userID uuid.UUID) error
	SoftDeleteBatch(ctx context.Context, ids []uuid.UUID) (int64, error)
	GetExpired(ctx context.Context, beforeTime time.Time) ([]ExpiredNotificationItem, error)
}

// CacheInterfaceForCleanup defines cache operations for cleanup
type CacheInterfaceForCleanup interface {
	RemoveFromInbox(ctx context.Context, userID uuid.UUID, notificationID uuid.UUID) error
}

// CleanupWorker handles auto-deletion of expired notifications
type CleanupWorker struct {
	notifyRepo NotificationRepositoryForCleanup
	cache      CacheInterfaceForCleanup
	runTime    time.Time
}

// NewCleanupWorker creates a new cleanup worker instance
func NewCleanupWorker(
	notifyRepo NotificationRepositoryForCleanup,
	cache CacheInterfaceForCleanup,
) *CleanupWorker {
	return &CleanupWorker{
		notifyRepo: notifyRepo,
		cache:      cache,
		runTime:    time.Date(0, 0, 0, 0, 0, 0, 0, time.UTC),
	}
}

// Start begins the cleanup loop (runs daily at midnight UTC)
func (w *CleanupWorker) Start(ctx context.Context) {
	logger.Info("Cleanup worker started - will run daily at midnight UTC")
	for {
		// Calculate next midnight UTC
		now := time.Now().UTC()
		nextMidnight := time.Date(now.Year(), now.Month(), now.Day(), 0, 0, 0, 0, time.UTC).Add(24 * time.Hour)
		waitDuration := nextMidnight.Sub(now)

		logger.Debug("Cleanup worker sleeping until next run",
			zap.Duration("wait", waitDuration),
			zap.Time("next_run", nextMidnight))

		select {
		case <-ctx.Done():
			logger.Info("Cleanup worker stopping")
			return
		case <-time.After(waitDuration):
			w.runCleanup(ctx)
		}
	}
}

// runCleanup executes the cleanup operation
func (w *CleanupWorker) runCleanup(ctx context.Context) {
	startTime := time.Now().UTC()
	logger.Info("Running cleanup worker - deleting expired notifications")

	// Get notifications with auto_delete_at in the past
	expiredAt := time.Now().UTC()
	expiredNotifications, err := w.notifyRepo.GetExpired(ctx, expiredAt)
	if err != nil {
		logger.Error("Failed to get expired notifications", zap.Error(err))
		return
	}

	if len(expiredNotifications) == 0 {
		logger.Info("No expired notifications found")
		return
	}

	// Batch soft-delete all expired notifications in a single statement
	ids := make([]uuid.UUID, 0, len(expiredNotifications))
	for _, n := range expiredNotifications {
		ids = append(ids, n.ID)
	}

	deletedCount, err := w.notifyRepo.SoftDeleteBatch(ctx, ids)
	if err != nil {
		logger.Error("Failed to batch soft delete expired notifications", zap.Error(err))
		return
	}

	// Remove deleted notifications from Redis cache (no batch API available)
	for _, n := range expiredNotifications {
		select {
		case <-ctx.Done():
			logger.Warn("Cleanup cache eviction interrupted by context cancellation",
				zap.Int64("deleted_in_db", deletedCount))
			return
		default:
		}

		if err := w.cache.RemoveFromInbox(ctx, n.UserID, n.ID); err != nil {
			logger.Warn("Failed to remove expired notification from application cache layers",
				zap.String("id", n.ID.String()),
				zap.Error(err))
		}
	}

	logger.Info("Cleanup worker completed processing cycle successfully",
		zap.Int64("deleted_count", deletedCount),
		zap.Int("cache_evictions_attempted", len(expiredNotifications)),
		zap.Duration("duration", time.Since(startTime)))
}