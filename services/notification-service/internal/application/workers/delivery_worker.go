// File: internal/application/workers/delivery_worker.go
// File: internal/application/workers/delivery_worker.go
package workers

import (
	"context"
	"fmt"
	"time"

	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// DeliveryRepositoryInterface defines delivery operations for the worker
type DeliveryRepositoryInterface interface {
	GetPendingDeliveries(ctx context.Context, limit int) ([]entities.NotificationDeliveryStatus, error)
	UpdateStatus(ctx context.Context, id int64, status string, statusMessage *string) error
	IncrementRetry(ctx context.Context, id int64, errMsg string) error
}

// NotificationRepositoryForDelivery defines notification operations
type NotificationRepositoryForDelivery interface {
	GetByID(ctx context.Context, id, userID uuid.UUID) (*entities.Notification, error)
}

// DeliveryWorker retries failed channel deliveries
type DeliveryWorker struct {
	deliveryRepo DeliveryRepositoryInterface
	notifyRepo   NotificationRepositoryForDelivery
	interval     time.Duration
	batchSize    int
	maxRetries   int16
}

// NewDeliveryWorker creates a new delivery worker instance
func NewDeliveryWorker(
	deliveryRepo DeliveryRepositoryInterface,
	notifyRepo NotificationRepositoryForDelivery,
	interval time.Duration,
	batchSize int,
) *DeliveryWorker {
	return &DeliveryWorker{
		deliveryRepo: deliveryRepo,
		notifyRepo:   notifyRepo,
		interval:     interval,
		batchSize:    batchSize,
		maxRetries:   3,
	}
}

// Start begins the delivery retry loop
func (w *DeliveryWorker) Start(ctx context.Context) {
	ticker := time.NewTicker(w.interval)
	defer ticker.Stop()

	logger.Info("Delivery retry worker started",
		zap.Duration("interval", w.interval),
		zap.Int("batch_size", w.batchSize))

	for {
		select {
		case <-ctx.Done():
			logger.Info("Delivery retry worker stopping")
			return
		case <-ticker.C:
			w.processPendingDeliveries(ctx)
		}
	}
}

// processPendingDeliveries retrieves and processes pending deliveries
func (w *DeliveryWorker) processPendingDeliveries(ctx context.Context) {
	// Bind explicit timeouts to the fetching operations to guard the transactional pool
	fetchCtx, cancel := context.WithTimeout(ctx, 10*time.Second)
	defer cancel()

	deliveries, err := w.deliveryRepo.GetPendingDeliveries(fetchCtx, w.batchSize)
	if err != nil {
		logger.Error("Failed to get pending deliveries", zap.Error(err))
		return
	}

	if len(deliveries) == 0 {
		return
	}

	logger.Debug("Processing pending deliveries", zap.Int("count", len(deliveries)))
	for _, delivery := range deliveries {
		w.processDelivery(ctx, delivery)
	}
}

// processDelivery processes a single delivery attempt
func (w *DeliveryWorker) processDelivery(ctx context.Context, delivery entities.NotificationDeliveryStatus) {
	// Guard external notification provider targets with an upper-bound processing context timeout window
	deliveryCtx, cancel := context.WithTimeout(ctx, 15*time.Second)
	defer cancel()

	var err error
	switch delivery.Channel {
	case "in_app":
		err = w.deliverInApp(deliveryCtx, delivery)
	case "email":
		err = w.deliverEmail(deliveryCtx, delivery)
	case "push":
		err = w.deliverPush(deliveryCtx, delivery)
	case "sms":
		err = w.deliverSMS(deliveryCtx, delivery)
	default:
		err = fmt.Errorf("unknown channel: %s", delivery.Channel)
	}

	if err != nil {
		logger.Warn("Delivery attempt failed, evaluating retry mechanics",
			zap.String("channel", delivery.Channel),
			zap.Int64("delivery_id", delivery.ID),
			zap.Int16("retry_count", delivery.RetryCount),
			zap.Error(err))

		newRetryCount := delivery.RetryCount + 1
		if newRetryCount >= w.maxRetries {
			errMsg := fmt.Sprintf("Delivery failed after %d retries: %v", w.maxRetries, err)
			if updateErr := w.deliveryRepo.UpdateStatus(ctx, delivery.ID, string(entities.DeliveryStatusFailed), &errMsg); updateErr != nil {
				logger.Error("Failed to mark delivery record as permanently failed", zap.Error(updateErr))
			}
		} else {
			if retryErr := w.deliveryRepo.IncrementRetry(ctx, delivery.ID, err.Error()); retryErr != nil {
				logger.Error("Failed to increment retry counter for delivery record", zap.Error(retryErr))
			}
		}
		return
	}

	successMsg := "Delivered successfully"
	if updateErr := w.deliveryRepo.UpdateStatus(ctx, delivery.ID, string(entities.DeliveryStatusDelivered), &successMsg); updateErr != nil {
		logger.Error("Failed to update status to delivered milestone", zap.Error(updateErr))
		return
	}

	logger.Debug("Delivery successful",
		zap.String("channel", delivery.Channel),
		zap.Int64("delivery_id", delivery.ID))
}

func (w *DeliveryWorker) deliverInApp(ctx context.Context, delivery entities.NotificationDeliveryStatus) error {
	// In-app delivery is synchronous: the notification is persisted and present
	// in the user's Redis inbox. Confirm it still exists before marking delivered.
	if _, err := w.notifyRepo.GetByID(ctx, delivery.NotificationID, delivery.UserID); err != nil {
		return fmt.Errorf("in-app delivery verification failed: %w", err)
	}
	return nil
}

func (w *DeliveryWorker) deliverEmail(ctx context.Context, delivery entities.NotificationDeliveryStatus) error {
	return fmt.Errorf("email delivery provider not configured")
}

func (w *DeliveryWorker) deliverPush(ctx context.Context, delivery entities.NotificationDeliveryStatus) error {
	return fmt.Errorf("push delivery provider not configured")
}

func (w *DeliveryWorker) deliverSMS(ctx context.Context, delivery entities.NotificationDeliveryStatus) error {
	return fmt.Errorf("sms delivery provider not configured")
}