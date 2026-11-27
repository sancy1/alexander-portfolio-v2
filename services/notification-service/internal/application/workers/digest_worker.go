// File: internal/application/workers/digest_worker.go
package workers

import (
	"context"
	"time"

	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// PreferenceRepositoryForDigest defines preference operations for digest
type PreferenceRepositoryForDigest interface {
	GetUsersWithDigestEnabled(ctx context.Context, frequency string) ([]struct {
		UserID     uuid.UUID `db:"user_id"`
		UserType   string    `db:"user_type"`
		DigestTime string    `db:"digest_time"`
	}, error)
	UpdateLastDigestSentAt(ctx context.Context, userID uuid.UUID) error
}

// NotificationRepositoryForDigest defines notification operations for digest
type NotificationRepositoryForDigest interface {
	GetUnreadByUserID(ctx context.Context, userID uuid.UUID, since time.Time) ([]entities.Notification, error)
}

// WebSocketBroadcasterForDigest defines WebSocket broadcast for digest
type WebSocketBroadcasterForDigest interface {
	BroadcastToUser(userID string, message interface{})
}

// DigestWorker sends aggregated notifications to users
type DigestWorker struct {
	prefRepo   PreferenceRepositoryForDigest
	notifyRepo NotificationRepositoryForDigest
	websocket  WebSocketBroadcasterForDigest
	frequency  string
	runTime    time.Time
}

// NewDigestWorker creates a new digest worker instance
func NewDigestWorker(
	prefRepo PreferenceRepositoryForDigest,
	notifyRepo NotificationRepositoryForDigest,
	websocket WebSocketBroadcasterForDigest,
	frequency string,
) *DigestWorker {
	// Parse digest time from config (default 09:00 for daily, :00 for hourly)
	var runTime time.Time
	if frequency == "hourly" {
		runTime = time.Date(0, 0, 0, 0, 0, 0, 0, time.UTC)
	} else {
		runTime = time.Date(0, 0, 0, 9, 0, 0, 0, time.UTC)
	}

	return &DigestWorker{
		prefRepo:   prefRepo,
		notifyRepo: notifyRepo,
		websocket:  websocket,
		frequency:  frequency,
		runTime:    runTime,
	}
}

// Start begins the digest loop
func (w *DigestWorker) Start(ctx context.Context) {
	logger.Info("Digest worker started",
		zap.String("frequency", w.frequency),
		zap.Time("target_time", w.runTime))

	for {
		now := time.Now().UTC()
		nextRun := w.calculateNextRun(now)
		waitDuration := nextRun.Sub(now)

		logger.Debug("Digest worker sleeping until next run",
			zap.String("frequency", w.frequency),
			zap.Duration("wait", waitDuration))

		select {
		case <-ctx.Done():
			logger.Info("Digest worker stopping", zap.String("frequency", w.frequency))
			return
		case <-time.After(waitDuration):
			w.processDigests(ctx)
		}
	}
}

// calculateNextRun determines the next execution time
func (w *DigestWorker) calculateNextRun(now time.Time) time.Time {
	if w.frequency == "hourly" {
		return time.Date(now.Year(), now.Month(), now.Day(), now.Hour()+1, 0, 0, 0, time.UTC)
	}

	// Daily: next day at configured time
	next := time.Date(now.Year(), now.Month(), now.Day(), w.runTime.Hour(), w.runTime.Minute(), 0, 0, time.UTC)
	if now.After(next) {
		next = next.Add(24 * time.Hour)
	}
	return next
}

// processDigests processes all users for this digest frequency
func (w *DigestWorker) processDigests(ctx context.Context) {
	logger.Info("Processing digests", zap.String("frequency", w.frequency))

	users, err := w.prefRepo.GetUsersWithDigestEnabled(ctx, w.frequency)
	if err != nil {
		logger.Error("Failed to get users for digest processing batch", zap.Error(err))
		return
	}

	periodDuration := 24 * time.Hour
	if w.frequency == "hourly" {
		periodDuration = 1 * time.Hour
	}
	since := time.Now().UTC().Add(-periodDuration)

	for _, user := range users {
		// Stop execution gracefully if microservice context shuts down mid-batch processing loop
		select {
		case <-ctx.Done():
			logger.Warn("Digest processing runner interrupted by server shutdown lifecycle context signal")
			return
		default:
		}

		w.processUserDigest(ctx, user.UserID, user.UserType, since)
	}
}

// processUserDigest processes a single user's digest collection routine
func (w *DigestWorker) processUserDigest(ctx context.Context, userID uuid.UUID, userType string, since time.Time) {
	notifications, err := w.notifyRepo.GetUnreadByUserID(ctx, userID, since)
	if err != nil {
		logger.Error("Failed to get notifications for digest payload compilation",
			zap.String("user_id", userID.String()),
			zap.Error(err))
		return
	}

	if len(notifications) == 0 {
		return
	}

	// Build digest metadata message map structure
	digestData := map[string]interface{}{
		"type":               "digest",
		"frequency":          w.frequency,
		"notification_count": len(notifications),
		"notifications":      notifications,
		"period_start":       since,
		"period_end":         time.Now().UTC(),
	}

	// Send streaming frame payloads via safe WebSocket interface abstractions
	if w.websocket != nil {
		w.websocket.BroadcastToUser(userID.String(), digestData)
	}

	// Update last digest sent datastore timestamp record metrics
	if err := w.prefRepo.UpdateLastDigestSentAt(ctx, userID); err != nil {
		logger.Warn("Failed to update last digest sent ledger timestamp state metrics inside storage layers",
			zap.String("user_id", userID.String()),
			zap.Error(err))
		return
	}

	logger.Debug("Digest payload broadcast completed safely and tracking structures updated successfully",
		zap.String("user_id", userID.String()),
		zap.String("frequency", w.frequency),
		zap.Int("notification_count", len(notifications)))
}