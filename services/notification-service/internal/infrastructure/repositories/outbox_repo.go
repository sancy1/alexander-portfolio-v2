// File: internal/infrastructure/repositories/outbox_repo.go
// Purpose: Repository for outbox message operations with explicit schema qualification
// Layer: Infrastructure

package repositories

import (
	"context"
	"database/sql"
	"time"

	"github.com/google/uuid"
	"github.com/jmoiron/sqlx"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	pkgerrors "github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/errors"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// OutboxRepository handles transactional outbox message operations for resilient distributed messaging.
type OutboxRepository struct {
	db *sqlx.DB
}

// NewOutboxRepository creates a new outbox repository instance.
func NewOutboxRepository(db *sqlx.DB) *OutboxRepository {
	return &OutboxRepository{
		db: db,
	}
}

// Create inserts a new pending transactional outbox record into the database.
func (r *OutboxRepository) Create(ctx context.Context, msg *entities.OutboxMessage) error {
	return createOutboxMessage(ctx, r.db, msg)
}

// createOutboxMessage performs the outbox INSERT against any sqlx.ExtContext
// (database or transaction), enabling atomic multi-write operations.
func createOutboxMessage(ctx context.Context, ext sqlx.ExtContext, msg *entities.OutboxMessage) error {
	if msg.Payload != nil {
		size := len(msg.Payload)
		msg.PayloadSizeBytes = &size
	}

	query := `
		INSERT INTO notification.outbox_messages (
			id, event_type, event_id, correlation_id, causation_id,
			routing_key, broker, payload, payload_size_bytes, status,
			retry_count, max_retries, delivery_guarantee, headers, is_relay, created_at
		) VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14, $15, $16)
	`

	_, err := ext.ExecContext(ctx, query,
		msg.ID, msg.EventType, msg.EventID, msg.CorrelationID, msg.CausationID,
		msg.RoutingKey, msg.Broker, msg.Payload, msg.PayloadSizeBytes, string(msg.Status),
		msg.RetryCount, msg.MaxRetries, msg.DeliveryGuarantee, msg.Headers, msg.IsRelay, msg.CreatedAt,
	)
	if err != nil {
		return pkgerrors.NewInfrastructureError("OutboxRepository", "Create", err)
	}

	logger.Debug("Outbox message created",
		zap.String("id", msg.ID.String()),
		zap.String("event_type", msg.EventType),
		zap.String("broker", msg.Broker))
	return nil
}

// GetPending retrieves un-published outbox records that have surpassed backoff window timeouts.
// Optimized with row-level locked isolation limits (FOR UPDATE SKIP LOCKED) to allow clean engine auto-scaling.
func (r *OutboxRepository) GetPending(ctx context.Context, limit int) ([]entities.OutboxMessage, error) {
	query := `
		SELECT 
			id, event_type, event_id, correlation_id, causation_id,
			routing_key, broker, payload, payload_size_bytes, status,
			processed_at, published_at, retry_count, max_retries,
			next_retry_at, last_error, COALESCE(error_details, '{}'::jsonb) as error_details, partition_key,
			headers, delivery_guarantee, is_relay, created_at, updated_at
		FROM notification.outbox_messages
		WHERE status = $1 
		  AND (next_retry_at IS NULL OR next_retry_at <= NOW())
		  AND retry_count < max_retries
		ORDER BY created_at ASC
		LIMIT $2
		FOR UPDATE SKIP LOCKED
	`
	rows, err := r.db.QueryxContext(ctx, query, string(entities.OutboxStatusPending), limit)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("OutboxRepository", "GetPending", err)
	}
	defer rows.Close()

	var messages []entities.OutboxMessage
	for rows.Next() {
		var message entities.OutboxMessage
		if err := rows.Scan(
			&message.ID, &message.EventType, &message.EventID, &message.CorrelationID, &message.CausationID,
			&message.RoutingKey, &message.Broker, &message.Payload, &message.PayloadSizeBytes, &message.Status,
			&message.ProcessedAt, &message.PublishedAt, &message.RetryCount, &message.MaxRetries,
			&message.NextRetryAt, &message.LastError, &message.ErrorDetails, &message.PartitionKey,
			&message.Headers, &message.DeliveryGuarantee, &message.IsRelay, &message.CreatedAt, &message.UpdatedAt,
		); err != nil {
			return nil, pkgerrors.NewInfrastructureError("OutboxRepository", "GetPending.scan", err)
		}
		messages = append(messages, message)
	}
	if err := rows.Err(); err != nil {
		return nil, pkgerrors.NewInfrastructureError("OutboxRepository", "GetPending.rows", err)
	}
	return messages, nil
}

// MarkAsSent logs structural execution closure for safely processed outbox items.
func (r *OutboxRepository) MarkAsSent(ctx context.Context, id uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.outbox_messages
		SET status = $2, processed_at = $3, published_at = $3, updated_at = $3
		WHERE id = $1
	`
	result, err := r.db.ExecContext(ctx, query, id, string(entities.OutboxStatusSent), now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("OutboxRepository", "MarkAsSent", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("OUTBOX_NOT_FOUND", "Outbox message not found", nil)
	}

	logger.Debug("Outbox message marked as sent", zap.String("id", id.String()))
	return nil
}

// MarkAsFailed stores error context metadata and schedules exponential transaction retry structures.
func (r *OutboxRepository) MarkAsFailed(ctx context.Context, msg entities.OutboxMessage) error {
	now := time.Now().UTC()
	errMsg := ""
	if msg.LastError != nil {
		errMsg = *msg.LastError
	}

	backoffSeconds := 1 << uint(msg.RetryCount)
	if backoffSeconds > 60 {
		backoffSeconds = 60
	}
	nextRetry := now.Add(time.Duration(backoffSeconds) * time.Second)

	query := `
		UPDATE notification.outbox_messages
		SET status = $2, retry_count = $3, last_error = $4, 
		    next_retry_at = $5, updated_at = $6
		WHERE id = $1
	`
	result, err := r.db.ExecContext(ctx, query, msg.ID, string(entities.OutboxStatusPending), msg.RetryCount, errMsg, nextRetry, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("OutboxRepository", "MarkAsFailed", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("OUTBOX_NOT_FOUND", "Outbox message not found", nil)
	}

	logger.Warn("Outbox message marked as failed, scheduled for retry",
		zap.String("id", msg.ID.String()),
		zap.Int16("retry_count", msg.RetryCount),
		zap.Time("next_retry_at", nextRetry))
	return nil
}

// MarkAsPermanentFailure escalates a broken outbox item safely into Dead Letter Queue (DLQ) state metrics.
func (r *OutboxRepository) MarkAsPermanentFailure(ctx context.Context, id uuid.UUID, errMsg string) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.outbox_messages
		SET status = $2, last_error = $3, updated_at = $4
		WHERE id = $1
	`
	result, err := r.db.ExecContext(ctx, query, id, string(entities.OutboxStatusFailed), errMsg, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("OutboxRepository", "MarkAsPermanentFailure", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("OUTBOX_NOT_FOUND", "Outbox message not found", nil)
	}

	logger.Error("Outbox message marked as permanent failure",
		zap.String("id", id.String()),
		zap.String("error", errMsg))
	return nil
}

// GetByEventID fetches a message by its upstream tracking ID to enforce absolute transactional idempotency.
func (r *OutboxRepository) GetByEventID(ctx context.Context, eventID string) (*entities.OutboxMessage, error) {
	query := `
		SELECT 
			id, event_type, event_id, correlation_id, causation_id,
			routing_key, broker, payload, payload_size_bytes, status,
			processed_at, published_at, retry_count, max_retries,
			next_retry_at, last_error, COALESCE(error_details, '{}'::jsonb) as error_details, partition_key,
			headers, delivery_guarantee, is_relay, created_at, updated_at
		FROM notification.outbox_messages
		WHERE event_id = $1
	`
	var msg entities.OutboxMessage
	err := r.db.GetContext(ctx, &msg, query, eventID)
	if err != nil {
		if err == sql.ErrNoRows {
			return nil, nil
		}
		return nil, pkgerrors.NewInfrastructureError("OutboxRepository", "GetByEventID", err)
	}
	return &msg, nil
}

// GetPendingForConsumer retrieves outbox messages that a specific consumer hasn't processed yet.
// This enables fan-out: each consumer sees only messages they haven't processed.
func (r *OutboxRepository) GetPendingForConsumer(ctx context.Context, consumerID string, limit int) ([]entities.OutboxMessage, error) {
	query := `
		SELECT 
			om.id, om.event_type, om.event_id, om.correlation_id, om.causation_id,
			om.routing_key, om.broker, om.payload, om.payload_size_bytes, om.status,
			om.processed_at, om.published_at, om.retry_count, om.max_retries,
			om.next_retry_at, om.last_error, COALESCE(om.error_details, '{}'::jsonb) as error_details, om.partition_key,
			om.headers, om.delivery_guarantee, om.is_relay, om.created_at, om.updated_at
		FROM notification.outbox_messages om
		LEFT JOIN notification.outbox_message_consumers omc 
			ON om.id = omc.outbox_message_id 
			AND omc.consumer_id = $1
		WHERE om.status = $2 
		  AND (om.next_retry_at IS NULL OR om.next_retry_at <= NOW())
		  AND om.retry_count < om.max_retries
		  AND omc.processed_at IS NULL
		ORDER BY om.created_at ASC
		LIMIT $3
	`
	rows, err := r.db.QueryxContext(ctx, query, consumerID, string(entities.OutboxStatusPending), limit)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("OutboxRepository", "GetPendingForConsumer", err)
	}
	defer rows.Close()

	var messages []entities.OutboxMessage
	for rows.Next() {
		var message entities.OutboxMessage
		if err := rows.Scan(
			&message.ID, &message.EventType, &message.EventID, &message.CorrelationID, &message.CausationID,
			&message.RoutingKey, &message.Broker, &message.Payload, &message.PayloadSizeBytes, &message.Status,
			&message.ProcessedAt, &message.PublishedAt, &message.RetryCount, &message.MaxRetries,
			&message.NextRetryAt, &message.LastError, &message.ErrorDetails, &message.PartitionKey,
			&message.Headers, &message.DeliveryGuarantee, &message.IsRelay, &message.CreatedAt, &message.UpdatedAt,
		); err != nil {
			return nil, pkgerrors.NewInfrastructureError("OutboxRepository", "GetPendingForConsumer.scan", err)
		}
		messages = append(messages, message)
	}
	if err := rows.Err(); err != nil {
		return nil, pkgerrors.NewInfrastructureError("OutboxRepository", "GetPendingForConsumer.rows", err)
	}
	return messages, nil
}

// MarkAsProcessedForConsumer marks an outbox message as processed for a specific consumer.
// This is idempotent - calling it multiple times for the same consumer is safe.
func (r *OutboxRepository) MarkAsProcessedForConsumer(ctx context.Context, messageID uuid.UUID, consumerID string) error {
	now := time.Now().UTC()
	query := `
		INSERT INTO notification.outbox_message_consumers (
			outbox_message_id, consumer_id, processed_at, created_at
		) VALUES ($1, $2, $3, $3)
		ON CONFLICT (outbox_message_id, consumer_id) 
		DO UPDATE SET 
			processed_at = EXCLUDED.processed_at,
			error = NULL
	`
	_, err := r.db.ExecContext(ctx, query, messageID, consumerID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("OutboxRepository", "MarkAsProcessedForConsumer", err)
	}

	logger.Debug("Outbox message marked as processed for consumer",
		zap.String("message_id", messageID.String()),
		zap.String("consumer_id", consumerID))
	return nil
}

// MarkAsFailedForConsumer marks an outbox message as failed for a specific consumer.
// This records the error but doesn't prevent other consumers from processing.
func (r *OutboxRepository) MarkAsFailedForConsumer(ctx context.Context, messageID uuid.UUID, consumerID string, err error) error {
	errMsg := ""
	if err != nil {
		errMsg = err.Error()
	}

	query := `
		INSERT INTO notification.outbox_message_consumers (
			outbox_message_id, consumer_id, error, created_at
		) VALUES ($1, $2, $3, NOW())
		ON CONFLICT (outbox_message_id, consumer_id) 
		DO UPDATE SET 
			error = EXCLUDED.error
	`
	_, err = r.db.ExecContext(ctx, query, messageID, consumerID, errMsg)
	if err != nil {
		return pkgerrors.NewInfrastructureError("OutboxRepository", "MarkAsFailedForConsumer", err)
	}

	logger.Warn("Outbox message marked as failed for consumer",
		zap.String("message_id", messageID.String()),
		zap.String("consumer_id", consumerID),
		zap.String("error", errMsg))
	return nil
}

// GetConsumerStatus returns the processing status for a specific consumer.
// Useful for monitoring and debugging.
func (r *OutboxRepository) GetConsumerStatus(ctx context.Context, consumerID string) (map[string]interface{}, error) {
	query := `
		SELECT 
			COUNT(*) as total_messages,
			COUNT(CASE WHEN processed_at IS NOT NULL THEN 1 END) as processed_count,
			COUNT(CASE WHEN processed_at IS NULL THEN 1 END) as pending_count,
			COUNT(CASE WHEN error IS NOT NULL THEN 1 END) as error_count,
			MAX(processed_at) as last_processed_at,
			MAX(created_at) as last_created_at
		FROM notification.outbox_message_consumers
		WHERE consumer_id = $1
	`
	
	var result struct {
		TotalMessages    int64      `db:"total_messages"`
		ProcessedCount   int64      `db:"processed_count"`
		PendingCount     int64      `db:"pending_count"`
		ErrorCount       int64      `db:"error_count"`
		LastProcessedAt  *time.Time `db:"last_processed_at"`
		LastCreatedAt    *time.Time `db:"last_created_at"`
	}
	
	err := r.db.GetContext(ctx, &result, query, consumerID)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("OutboxRepository", "GetConsumerStatus", err)
	}
	
	return map[string]interface{}{
		"consumer_id":        consumerID,
		"total_messages":     result.TotalMessages,
		"processed_count":    result.ProcessedCount,
		"pending_count":      result.PendingCount,
		"error_count":        result.ErrorCount,
		"last_processed_at":  result.LastProcessedAt,
		"last_created_at":    result.LastCreatedAt,
	}, nil
}