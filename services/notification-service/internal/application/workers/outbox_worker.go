// File: internal/application/workers/outbox_worker.go
package workers

import (
	"context"
	"encoding/json"
	"time"

	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// OutboxRepositoryInterface defines outbox operations for the worker
type OutboxRepositoryInterface interface {
	// GetPending fetches unhandled outbox messages. Implementation must apply:
	// SELECT ... WHERE status IN ('pending', 'failed') AND (next_retry_at IS NULL OR next_retry_at <= NOW())
	// ORDER BY created_at ASC LIMIT $1 FOR UPDATE SKIP LOCKED
	GetPending(ctx context.Context, limit int) ([]entities.OutboxMessage, error)
	MarkAsSent(ctx context.Context, id uuid.UUID) error
	MarkAsFailed(ctx context.Context, msg entities.OutboxMessage) error
	MarkAsPermanentFailure(ctx context.Context, id uuid.UUID, errMsg string) error
}

// RabbitMQPublisherInterface defines publish operations
type RabbitMQPublisherInterface interface {
	PublishNotification(ctx context.Context, userID, notificationID, priority string, payload interface{}) error
}

// OutboxWorker processes pending outbox messages with exponential backoff
type OutboxWorker struct {
	outboxRepo OutboxRepositoryInterface
	publisher  RabbitMQPublisherInterface
	interval   time.Duration
	batchSize  int
	maxRetries int16
}

// NewOutboxWorker creates a new outbox worker instance
func NewOutboxWorker(
	outboxRepo OutboxRepositoryInterface,
	publisher RabbitMQPublisherInterface,
	interval time.Duration,
	batchSize int,
) *OutboxWorker {
	return &OutboxWorker{
		outboxRepo: outboxRepo,
		publisher:  publisher,
		interval:   interval,
		batchSize:  batchSize,
		maxRetries: 5, // Caps active processing evaluation thresholds
	}
}

// Start begins the outbox processing loop
func (w *OutboxWorker) Start(ctx context.Context) {
	ticker := time.NewTicker(w.interval)
	defer ticker.Stop()

	logger.Info("Outbox worker started",
		zap.Duration("interval", w.interval),
		zap.Int("batch_size", w.batchSize),
		zap.Int16("max_retries", w.maxRetries))

	for {
		select {
		case <-ctx.Done():
			logger.Info("Outbox worker stopping execution loop context gracefully")
			return
		case <-ticker.C:
			w.processPendingMessages(ctx)
		}
	}
}

// processPendingMessages retrieves and processes pending outbox messages
func (w *OutboxWorker) processPendingMessages(ctx context.Context) {
	messages, err := w.outboxRepo.GetPending(ctx, w.batchSize)
	if err != nil {
		logger.Error("Failed to get pending outbox messages from transaction registry", zap.Error(err))
		return
	}

	if len(messages) == 0 {
		return
	}

	logger.Debug("Processing pending outbox messages", zap.Int("count", len(messages)))
	for i := range messages {
		// Crucial structural guard: Verify context hasn't died during a long execution batch loop
		select {
		case <-ctx.Done():
			logger.Warn("Outbox processing batch loop broken due to mid-execution context closing")
			return
		default:
			w.processMessage(ctx, &messages[i])
		}
	}
}

// processMessage processes a single outbox message safely using pointers
func (w *OutboxWorker) processMessage(ctx context.Context, msg *entities.OutboxMessage) {
	var payload map[string]interface{}
	if err := json.Unmarshal(msg.Payload, &payload); err != nil {
		logger.Error("Poison Pill Detected: Failed to parse outbox message payload JSON raw definitions",
			zap.String("id", msg.ID.String()),
			zap.Error(err))
		
		// Immediately push corrupted payloads to permanent failure state to prevent infinite system loop processing
		_ = w.outboxRepo.MarkAsPermanentFailure(ctx, msg.ID, "Invalid JSON structure: "+err.Error())
		return
	}

	// Extract contextual tracking configurations from metadata payload properties
	var userID, notificationID, priority string
	priority = entities.PriorityNormal // Baseline default fallback

	if data, ok := payload["data"].(map[string]interface{}); ok {
		if id, ok := data["id"].(string); ok {
			notificationID = id
		}
		if p, ok := data["priority"].(string); ok {
			priority = p
		}
	}

	// Safely evaluate alternate key mappings for target identification strings
	if uid, ok := payload["userId"].(string); ok {
		userID = uid
	} else if uidAlt, ok := payload["user_id"].(string); ok {
		userID = uidAlt
	}

	// Attempt to publish payload to our communication event router broker
	err := w.publisher.PublishNotification(ctx, userID, notificationID, priority, payload)
	if err != nil {
		logger.Warn("Failed to publish outbox event message down pipeline streams",
			zap.String("id", msg.ID.String()),
			zap.Int16("current_retry_count", msg.RetryCount),
			zap.Error(err))

		msg.IncrementRetry()
		msg.MarkAsFailed(err)

		if msg.RetryCount >= w.maxRetries {
			// Threshold broken: Flag as permanent dead-letter failure checkpoint
			_ = w.outboxRepo.MarkAsPermanentFailure(ctx, msg.ID, err.Error())
			logger.Error("Outbox message permanently failed after reaching max active threshold limits",
				zap.String("id", msg.ID.String()),
				zap.Int16("total_attempts", msg.RetryCount))
		} else {
			// Update database record flags and state tracking values
			_ = w.outboxRepo.MarkAsFailed(ctx, *msg)
		}
		return
	}

	// Message delivered successfully: Mark record complete
	msg.MarkAsSent()
	if err := w.outboxRepo.MarkAsSent(ctx, msg.ID); err != nil {
		logger.Error("Failed to mark outbox message as sent database transaction milestone",
			zap.String("id", msg.ID.String()),
			zap.Error(err))
		return
	}

	logger.Debug("Outbox message published successfully to transport routing stream",
		zap.String("id", msg.ID.String()),
		zap.String("user_id", userID))
}