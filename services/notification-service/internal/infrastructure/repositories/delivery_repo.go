// File: internal/infrastructure/repositories/delivery_repo.go
package repositories

import (
	"context"
	"time"

	"github.com/google/uuid"
	"github.com/jmoiron/sqlx"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	pkgerrors "github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/errors"
)

// DeliveryRepository handles fine-grained channel delivery logs and state machine transitions.
type DeliveryRepository struct {
	db *sqlx.DB
}

// NewDeliveryRepository creates a new delivery repository instance.
func NewDeliveryRepository(db *sqlx.DB) *DeliveryRepository {
	return &DeliveryRepository{
		db: db,
	}
}

// Create inserts a singular target dispatch channel lifecycle log into the database.
func (r *DeliveryRepository) Create(ctx context.Context, delivery *entities.NotificationDeliveryStatus) error {
	query := `
		INSERT INTO notification.notification_delivery_status (
			notification_id, user_id, channel, status, retry_count, max_retries,
			next_retry_at, created_at, provider_reference, device_id
		) VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10)
	`
	_, err := r.db.ExecContext(ctx, query,
		delivery.NotificationID, delivery.UserID, delivery.Channel, string(delivery.Status),
		delivery.RetryCount, delivery.MaxRetries, delivery.NextRetryAt,
		delivery.CreatedAt, delivery.ProviderReference, delivery.DeviceID,
	)
	if err != nil {
		return pkgerrors.NewInfrastructureError("DeliveryRepository", "Create", err)
	}
	return nil
}

// CreateBatch performs a performance-optimized bulk insert operation via NamedExecContext.
func (r *DeliveryRepository) CreateBatch(ctx context.Context, deliveries []entities.NotificationDeliveryStatus) error {
	if len(deliveries) == 0 {
		return nil
	}

	query := `
		INSERT INTO notification.notification_delivery_status (
			notification_id, user_id, channel, status, retry_count, max_retries,
			next_retry_at, created_at, provider_reference, device_id
		) VALUES (
			:notification_id, :user_id, :channel, :status, :retry_count, :max_retries,
			:next_retry_at, :created_at, :provider_reference, :device_id
		)
	`

	_, err := r.db.NamedExecContext(ctx, query, deliveries)
	if err != nil {
		return pkgerrors.NewInfrastructureError("DeliveryRepository", "CreateBatch", err)
	}
	return nil
}

// UpdateStatus moves a precise provider delivery row through its localized state lifecycle.
func (r *DeliveryRepository) UpdateStatus(ctx context.Context, id int64, status string, statusMessage *string) error {
	now := time.Now().UTC()
	var query string
	var err error

	switch status {
	case string(entities.DeliveryStatusSent):
		query = `UPDATE notification.notification_delivery_status SET status = $2, sent_at = $3, updated_at = $3 WHERE id = $1`
		_, err = r.db.ExecContext(ctx, query, id, status, now)
	case string(entities.DeliveryStatusDelivered):
		query = `UPDATE notification.notification_delivery_status SET status = $2, delivered_at = $3, updated_at = $3 WHERE id = $1`
		_, err = r.db.ExecContext(ctx, query, id, status, now)
	case string(entities.DeliveryStatusFailed):
		query = `UPDATE notification.notification_delivery_status SET status = $2, failed_at = $3, status_message = $4, updated_at = $3 WHERE id = $1`
		_, err = r.db.ExecContext(ctx, query, id, status, now, statusMessage)
	default:
		query = `UPDATE notification.notification_delivery_status SET status = $2, updated_at = $3 WHERE id = $1`
		_, err = r.db.ExecContext(ctx, query, id, status, now)
	}

	if err != nil {
		return pkgerrors.NewInfrastructureError("DeliveryRepository", "UpdateStatus", err)
	}
	return nil
}

// GetPendingDeliveries scans rows stuck in retry cycles requiring immediate service worker evaluation.
// Uses explicit rows.Scan (matching the pattern in notification_repo/event_repo) to avoid the
// sqlx StructScan prepared-statement binding issue that previously disabled the delivery worker.
func (r *DeliveryRepository) GetPendingDeliveries(ctx context.Context, limit int) ([]entities.NotificationDeliveryStatus, error) {
	query := `
		SELECT
			id, notification_id, user_id, channel, status, status_message,
			retry_count, max_retries, next_retry_at, created_at, updated_at,
			sent_at, delivered_at, failed_at, provider_reference, provider_response,
			ip_address, user_agent, device_id
		FROM notification.notification_delivery_status
		WHERE status = $1
		  AND (next_retry_at IS NULL OR next_retry_at <= NOW())
		  AND retry_count < max_retries
		ORDER BY created_at ASC
		LIMIT $2
	`
	rows, err := r.db.QueryxContext(ctx, query, string(entities.DeliveryStatusPending), limit)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("DeliveryRepository", "GetPendingDeliveries", err)
	}
	defer rows.Close()

	var deliveries []entities.NotificationDeliveryStatus
	for rows.Next() {
		var d entities.NotificationDeliveryStatus
		if err := rows.Scan(
			&d.ID, &d.NotificationID, &d.UserID, &d.Channel, &d.Status, &d.StatusMessage,
			&d.RetryCount, &d.MaxRetries, &d.NextRetryAt, &d.CreatedAt, &d.UpdatedAt,
			&d.SentAt, &d.DeliveredAt, &d.FailedAt, &d.ProviderReference, &d.ProviderResponse,
			&d.IPAddress, &d.UserAgent, &d.DeviceID,
		); err != nil {
			return nil, pkgerrors.NewInfrastructureError("DeliveryRepository", "GetPendingDeliveries.scan", err)
		}
		deliveries = append(deliveries, d)
	}
	if err := rows.Err(); err != nil {
		return nil, pkgerrors.NewInfrastructureError("DeliveryRepository", "GetPendingDeliveries.rows", err)
	}
	return deliveries, nil
}

// IncrementRetry dynamically advances execution step bounds with safe exponential backoff calculations.
func (r *DeliveryRepository) IncrementRetry(ctx context.Context, id int64, errMsg string) error {
	var currentRetry int16
	getQuery := `SELECT retry_count FROM notification.notification_delivery_status WHERE id = $1`
	err := r.db.GetContext(ctx, &currentRetry, getQuery, id)
	if err != nil {
		return pkgerrors.NewInfrastructureError("DeliveryRepository", "IncrementRetry.get", err)
	}

	newRetry := currentRetry + 1
	backoffSeconds := 1 << uint(newRetry)
	if backoffSeconds > 60 {
		backoffSeconds = 60
	}
	nextRetry := time.Now().UTC().Add(time.Duration(backoffSeconds) * time.Second)

	query := `
		UPDATE notification.notification_delivery_status
		SET retry_count = $2, next_retry_at = $3, status_message = $4, updated_at = NOW()
		WHERE id = $1
	`
	_, err = r.db.ExecContext(ctx, query, id, newRetry, nextRetry, errMsg)
	if err != nil {
		return pkgerrors.NewInfrastructureError("DeliveryRepository", "IncrementRetry.update", err)
	}
	return nil
}

// GetByNotificationID reads dispatch metadata across all target infrastructure provider fields.
func (r *DeliveryRepository) GetByNotificationID(ctx context.Context, notificationID uuid.UUID) ([]entities.NotificationDeliveryStatus, error) {
	query := `
		SELECT
			id, notification_id, user_id, channel, status, status_message,
			retry_count, max_retries, next_retry_at, created_at, updated_at,
			sent_at, delivered_at, failed_at, provider_reference, provider_response,
			ip_address, user_agent, device_id
		FROM notification.notification_delivery_status
		WHERE notification_id = $1
		ORDER BY channel
	`
	rows, err := r.db.QueryxContext(ctx, query, notificationID)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("DeliveryRepository", "GetByNotificationID", err)
	}
	defer rows.Close()

	var deliveries []entities.NotificationDeliveryStatus
	for rows.Next() {
		var d entities.NotificationDeliveryStatus
		if err := rows.Scan(
			&d.ID, &d.NotificationID, &d.UserID, &d.Channel, &d.Status, &d.StatusMessage,
			&d.RetryCount, &d.MaxRetries, &d.NextRetryAt, &d.CreatedAt, &d.UpdatedAt,
			&d.SentAt, &d.DeliveredAt, &d.FailedAt, &d.ProviderReference, &d.ProviderResponse,
			&d.IPAddress, &d.UserAgent, &d.DeviceID,
		); err != nil {
			return nil, pkgerrors.NewInfrastructureError("DeliveryRepository", "GetByNotificationID.scan", err)
		}
		deliveries = append(deliveries, d)
	}
	if err := rows.Err(); err != nil {
		return nil, pkgerrors.NewInfrastructureError("DeliveryRepository", "GetByNotificationID.rows", err)
	}
	return deliveries, nil
}