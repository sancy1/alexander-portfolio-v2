// File: internal/infrastructure/repositories/event_repo.go
// Purpose: Repository for central event store operations
// Layer: Infrastructure Repositories

package repositories

import (
	"context"
	"database/sql"
	"encoding/json"
	"errors"
	"fmt"
	"time"

	"github.com/google/uuid"
	"github.com/jmoiron/sqlx"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// EventRepository handles central event store operations
type EventRepository struct {
	db *sqlx.DB
}

// NewEventRepository creates a new event repository
func NewEventRepository(db *sqlx.DB) *EventRepository {
	return &EventRepository{db: db}
}

// InsertIfNotExists inserts an event if it doesn't already exist (by EventID)
// Returns true if inserted, false if already exists (duplicate)
func (r *EventRepository) InsertIfNotExists(ctx context.Context, event *entities.Event) (bool, error) {
	query := `
		INSERT INTO notification.events (
			id,
			event_id,
			event_type,
			source_service,
			user_id,
			user_type,
			payload,
			metadata,
			created_at
		) VALUES (
			$1, $2, $3, $4, $5, $6, $7::jsonb, $8::jsonb, $9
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

	// Convert payload to JSONB - Payload is already []byte containing JSON
	// Convert to string for PostgreSQL JSONB
	payloadJSON := string(event.Payload)
	if payloadJSON == "" {
		payloadJSON = "{}"
	}

	// Convert metadata to JSONB if present
	var metadataJSON []byte
	var err error
	if event.Metadata != nil {
		metadataJSON, err = json.Marshal(event.Metadata)
		if err != nil {
			return false, err
		}
	} else {
		metadataJSON = []byte("{}")
	}

	var insertedID uuid.UUID
	err = r.db.QueryRowContext(ctx, query,
		id,
		event.EventID,
		event.EventType,
		event.SourceService,
		event.UserID,
		event.UserType,
		payloadJSON,
		metadataJSON,
		createdAt,
	).Scan(&insertedID)

	if err != nil {
		if errors.Is(err, sql.ErrNoRows) {
			return false, nil
		}
		logger.Error("Failed to insert event",
			zap.String("event_id", event.EventID.String()),
			zap.String("source_service", event.SourceService),
			zap.Error(err))
		return false, err
	}

	event.ID = insertedID
	event.CreatedAt = createdAt

	return true, nil
}

// GetByEventID retrieves an event by its original event ID
func (r *EventRepository) GetByEventID(ctx context.Context, eventID uuid.UUID) (*entities.Event, error) {
	var event entities.Event
	var payloadJSON []byte
	var metadataJSON []byte

	query := `
		SELECT id, event_id, event_type, source_service, user_id, user_type, 
		       payload, metadata, processed_at, created_at
		FROM notification.events
		WHERE event_id = $1
	`

	err := r.db.QueryRowContext(ctx, query, eventID).Scan(
		&event.ID,
		&event.EventID,
		&event.EventType,
		&event.SourceService,
		&event.UserID,
		&event.UserType,
		&payloadJSON,
		&metadataJSON,
		&event.ProcessedAt,
		&event.CreatedAt,
	)

	if err != nil {
		if errors.Is(err, sql.ErrNoRows) {
			return nil, nil
		}
		return nil, err
	}

	// Payload is already []byte, assign directly
	event.Payload = payloadJSON

	// Unmarshal metadata
	if len(metadataJSON) > 0 {
		if err := json.Unmarshal(metadataJSON, &event.Metadata); err != nil {
			return nil, err
		}
	}

	return &event, nil
}

// GetBySourceService retrieves events from a specific source service (optimized single query with retry)
func (r *EventRepository) GetBySourceService(ctx context.Context, sourceService string, limit, offset int) ([]entities.Event, int64, error) {
	var events []entities.Event
	var total int64

	// Optimized single query using window function for count
	query := `
		SELECT 
			id, event_id, event_type, source_service, user_id, user_type, 
			payload, metadata, processed_at, created_at,
			COUNT(*) OVER() as total_count
		FROM notification.events
		WHERE source_service = $1
		ORDER BY created_at DESC
		LIMIT $2 OFFSET $3
	`

	// Execute with retry logic
	err := RetryWithBackoff(ctx, "GetBySourceService", func() error {
		rows, err := r.db.QueryxContext(ctx, query, sourceService, limit, offset)
		if err != nil {
			return err
		}
		defer rows.Close()

		// Reset events slice for retry
		events = nil
		total = 0

		for rows.Next() {
			var event entities.Event
			var payloadJSON []byte
			var metadataJSON []byte
			var totalCount int64

			if err := rows.Scan(
				&event.ID,
				&event.EventID,
				&event.EventType,
				&event.SourceService,
				&event.UserID,
				&event.UserType,
				&payloadJSON,
				&metadataJSON,
				&event.ProcessedAt,
				&event.CreatedAt,
				&totalCount,
			); err != nil {
				return err
			}

			// Set total from window function (same for all rows)
			total = totalCount

			// Payload is already []byte, assign directly
			event.Payload = payloadJSON

			// Unmarshal metadata
			if len(metadataJSON) > 0 {
				if err := json.Unmarshal(metadataJSON, &event.Metadata); err != nil {
					return err
				}
			}

			events = append(events, event)
		}

		return rows.Err()
	})

	if err != nil {
		return nil, 0, err
	}

	return events, total, nil
}

// GetByEventType retrieves events of a specific type (optimized single query with retry)
func (r *EventRepository) GetByEventType(ctx context.Context, eventType string, limit, offset int) ([]entities.Event, int64, error) {
	var events []entities.Event
	var total int64

	// Optimized single query using window function for count
	query := `
		SELECT 
			id, event_id, event_type, source_service, user_id, user_type, 
			payload, metadata, processed_at, created_at,
			COUNT(*) OVER() as total_count
		FROM notification.events
		WHERE event_type = $1
		ORDER BY created_at DESC
		LIMIT $2 OFFSET $3
	`

	// Execute with retry logic
	err := RetryWithBackoff(ctx, "GetByEventType", func() error {
		rows, err := r.db.QueryxContext(ctx, query, eventType, limit, offset)
		if err != nil {
			return err
		}
		defer rows.Close()

		// Reset events slice for retry
		events = nil
		total = 0

		for rows.Next() {
			var event entities.Event
			var payloadJSON []byte
			var metadataJSON []byte
			var totalCount int64

			if err := rows.Scan(
				&event.ID,
				&event.EventID,
				&event.EventType,
				&event.SourceService,
				&event.UserID,
				&event.UserType,
				&payloadJSON,
				&metadataJSON,
				&event.ProcessedAt,
				&event.CreatedAt,
				&totalCount,
			); err != nil {
				return err
			}

			// Set total from window function (same for all rows)
			total = totalCount

			// Payload is already []byte, assign directly
			event.Payload = payloadJSON

			// Unmarshal metadata
			if len(metadataJSON) > 0 {
				if err := json.Unmarshal(metadataJSON, &event.Metadata); err != nil {
					return err
				}
			}

			events = append(events, event)
		}

		return rows.Err()
	})

	if err != nil {
		return nil, 0, err
	}

	return events, total, nil
}

// GetByUserID retrieves events for a specific user (optimized single query with retry)
func (r *EventRepository) GetByUserID(ctx context.Context, userID uuid.UUID, limit, offset int) ([]entities.Event, int64, error) {
	var events []entities.Event
	var total int64

	// Optimized single query using window function for count
	query := `
		SELECT 
			id, event_id, event_type, source_service, user_id, user_type, 
			payload, metadata, processed_at, created_at,
			COUNT(*) OVER() as total_count
		FROM notification.events
		WHERE user_id = $1
		ORDER BY created_at DESC
		LIMIT $2 OFFSET $3
	`

	// Execute with retry logic
	err := RetryWithBackoff(ctx, "GetByUserID", func() error {
		rows, err := r.db.QueryxContext(ctx, query, userID, limit, offset)
		if err != nil {
			return err
		}
		defer rows.Close()

		// Reset events slice for retry
		events = nil
		total = 0

		for rows.Next() {
			var event entities.Event
			var payloadJSON []byte
			var metadataJSON []byte
			var totalCount int64

			if err := rows.Scan(
				&event.ID,
				&event.EventID,
				&event.EventType,
				&event.SourceService,
				&event.UserID,
				&event.UserType,
				&payloadJSON,
				&metadataJSON,
				&event.ProcessedAt,
				&event.CreatedAt,
				&totalCount,
			); err != nil {
				return err
			}

			// Set total from window function (same for all rows)
			total = totalCount

			// Payload is already []byte, assign directly
			event.Payload = payloadJSON

			// Unmarshal metadata
			if len(metadataJSON) > 0 {
				if err := json.Unmarshal(metadataJSON, &event.Metadata); err != nil {
					return err
				}
			}

			events = append(events, event)
		}

		return rows.Err()
	})

	if err != nil {
		return nil, 0, err
	}

	return events, total, nil
}

// GetByUserIDWithFilters retrieves events for a specific user with optional
// eventType and sourceService filters. Either filter may be nil to skip it.
func (r *EventRepository) GetByUserIDWithFilters(ctx context.Context, userID uuid.UUID, eventType, sourceService *string, limit, offset int) ([]entities.Event, int64, error) {
	var events []entities.Event
	var total int64

	query := `
		SELECT
			id, event_id, event_type, source_service, user_id, user_type,
			payload, metadata, processed_at, created_at,
			COUNT(*) OVER() as total_count
		FROM notification.events
		WHERE user_id = $1
	`
	args := []interface{}{userID}
	argIdx := 2

	if eventType != nil && *eventType != "" {
		query += fmt.Sprintf(" AND event_type = $%d", argIdx)
		args = append(args, *eventType)
		argIdx++
	}
	if sourceService != nil && *sourceService != "" {
		query += fmt.Sprintf(" AND source_service = $%d", argIdx)
		args = append(args, *sourceService)
		argIdx++
	}

	query += fmt.Sprintf(" ORDER BY created_at DESC LIMIT $%d OFFSET $%d", argIdx, argIdx+1)
	args = append(args, limit, offset)

	err := RetryWithBackoff(ctx, "GetByUserIDWithFilters", func() error {
		rows, err := r.db.QueryxContext(ctx, query, args...)
		if err != nil {
			return err
		}
		defer rows.Close()

		events = nil
		total = 0

		for rows.Next() {
			var event entities.Event
			var payloadJSON []byte
			var metadataJSON []byte
			var totalCount int64

			if err := rows.Scan(
				&event.ID,
				&event.EventID,
				&event.EventType,
				&event.SourceService,
				&event.UserID,
				&event.UserType,
				&payloadJSON,
				&metadataJSON,
				&event.ProcessedAt,
				&event.CreatedAt,
				&totalCount,
			); err != nil {
				return err
			}

			total = totalCount
			event.Payload = payloadJSON

			if len(metadataJSON) > 0 {
				if err := json.Unmarshal(metadataJSON, &event.Metadata); err != nil {
					return err
				}
			}

			events = append(events, event)
		}

		return rows.Err()
	})

	if err != nil {
		return nil, 0, err
	}

	return events, total, nil
}

// MarkAsProcessed marks an event as processed
func (r *EventRepository) MarkAsProcessed(ctx context.Context, eventID uuid.UUID) error {
	query := `UPDATE notification.events SET processed_at = CURRENT_TIMESTAMP WHERE event_id = $1`
	_, err := r.db.ExecContext(ctx, query, eventID)
	if err != nil {
		logger.Error("Failed to mark event as processed",
			zap.String("event_id", eventID.String()),
			zap.Error(err))
		return err
	}
	return nil
}

// GetUnprocessed retrieves unprocessed events
func (r *EventRepository) GetUnprocessed(ctx context.Context, limit int) ([]entities.Event, error) {
	var events []entities.Event

	query := `
		SELECT id, event_id, event_type, source_service, user_id, user_type, 
		       payload, metadata, processed_at, created_at
		FROM notification.events
		WHERE processed_at IS NULL
		ORDER BY created_at ASC
		LIMIT $1
	`

	rows, err := r.db.QueryxContext(ctx, query, limit)
	if err != nil {
		return nil, err
	}
	defer rows.Close()

	for rows.Next() {
		var event entities.Event
		var payloadJSON []byte
		var metadataJSON []byte

		if err := rows.Scan(
			&event.ID,
			&event.EventID,
			&event.EventType,
			&event.SourceService,
			&event.UserID,
			&event.UserType,
			&payloadJSON,
			&metadataJSON,
			&event.ProcessedAt,
			&event.CreatedAt,
		); err != nil {
			return nil, err
		}

		// Payload is already []byte, assign directly
		event.Payload = payloadJSON

		// Unmarshal metadata
		if len(metadataJSON) > 0 {
			if err := json.Unmarshal(metadataJSON, &event.Metadata); err != nil {
				return nil, err
			}
		}

		events = append(events, event)
	}

	if err := rows.Err(); err != nil {
		return nil, err
	}

	return events, nil
}
