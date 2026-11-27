// File: internal/infrastructure/repositories/inbox_repo.go
package repositories

import (
	"context"
	"database/sql"
	"errors"
	"time"

	"github.com/google/uuid"
	"github.com/jmoiron/sqlx"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// InboxRepository handles inbox message operations for idempotency
type InboxRepository struct {
	db *sqlx.DB
}

// NewInboxRepository creates a new inbox repository
func NewInboxRepository(db *sqlx.DB) *InboxRepository {
	return &InboxRepository{db: db}
}

// InsertIfNotExists inserts an inbox message if it doesn't already exist (by EventId)
func (r *InboxRepository) InsertIfNotExists(ctx context.Context, event *entities.InboxMessage) (bool, error) {
	// Clean standard ASCII query string free of unicode space artifacts
	query := `
		INSERT INTO notification.inbox_messages (
			id,
			event_id,
			event_type,
			routing_key,
			payload,
			received_at,
			processed,
			created_at
		) VALUES (
			$1, $2, $3, $4, $5, $6, $7, $8
		)
		ON CONFLICT (event_id) DO NOTHING
		RETURNING id
	`

	id := event.ID
	if id == uuid.Nil {
		id = uuid.New()
	}

	createdAt := event.CreatedAt
	if createdAt.IsZero() {
		createdAt = time.Now().UTC()
	}

	receivedAt := event.ReceivedAt
	if receivedAt.IsZero() {
		receivedAt = time.Now().UTC()
	}

	var insertedID uuid.UUID
	err := r.db.QueryRowContext(ctx, query,
		id,
		event.EventID,
		event.EventType,
		event.RoutingKey,
		event.Payload,
		receivedAt,
		event.Processed,
		createdAt,
	).Scan(&insertedID)

	if err != nil {
		if errors.Is(err, sql.ErrNoRows) {
			return false, nil
		}
		logger.Error("Failed to insert inbox message",
			zap.String("event_id", event.EventID.String()),
			zap.Error(err))
		return false, err
	}

	// Assign back only upon successful insertion
	event.ID = insertedID
	event.CreatedAt = createdAt
	event.ReceivedAt = receivedAt

	return true, nil
}

// MarkAsProcessed marks an inbox message as processed
func (r *InboxRepository) MarkAsProcessed(ctx context.Context, eventID uuid.UUID) error {
	query := `UPDATE notification.inbox_messages SET processed = true WHERE event_id = $1`
	_, err := r.db.ExecContext(ctx, query, eventID)
	if err != nil {
		logger.Error("Failed to mark inbox message as processed",
			zap.String("event_id", eventID.String()),
			zap.Error(err))
		return err
	}

	return nil
}

// GetByEventID retrieves an inbox message by event ID
func (r *InboxRepository) GetByEventID(ctx context.Context, eventID uuid.UUID) (*entities.InboxMessage, error) {
	var msg entities.InboxMessage
	query := `
		SELECT id, event_id, event_type, routing_key, payload, received_at, processed, created_at 
		FROM notification.inbox_messages 
		WHERE event_id = $1
	`
	err := r.db.GetContext(ctx, &msg, query, eventID)
	if err != nil {
		if errors.Is(err, sql.ErrNoRows) {
			return nil, nil
		}
		return nil, err
	}

	return &msg, nil
}

// GetUnprocessed retrieves unprocessed inbox messages
func (r *InboxRepository) GetUnprocessed(ctx context.Context, limit int) ([]entities.InboxMessage, error) {
	var messages []entities.InboxMessage
	query := `
		SELECT 
			id, 
			event_id, 
			event_type, 
			routing_key, 
			payload, 
			received_at, 
			processed, 
			created_at
		FROM notification.inbox_messages 
		WHERE processed = false 
		ORDER BY received_at ASC 
		LIMIT $1
	`
	err := r.db.SelectContext(ctx, &messages, query, limit)
	if err != nil {
		return nil, err
	}

	return messages, nil
}

// CleanupOldMessages removes processed inbox messages older than the specified duration
func (r *InboxRepository) CleanupOldMessages(ctx context.Context, olderThan time.Duration) error {
	cutoff := time.Now().UTC().Add(-olderThan)
	query := `DELETE FROM notification.inbox_messages WHERE processed = true AND created_at < $1`
	result, err := r.db.ExecContext(ctx, query, cutoff)
	if err != nil {
		logger.Error("Failed to cleanup old inbox messages",
			zap.Time("cutoff", cutoff),
			zap.Error(err))
		return err
	}

	rowsAffected, _ := result.RowsAffected()
	logger.Info("Cleaned up old inbox messages",
		zap.Int64("count", rowsAffected),
		zap.Time("cutoff", cutoff))

	return nil
}