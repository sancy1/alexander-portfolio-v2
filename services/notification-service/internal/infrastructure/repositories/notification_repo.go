// File: internal/infrastructure/repositories/notification_repo.go
// Purpose: Repository for notification operations with explicit schema qualification
// Layer: Infrastructure

package repositories

import (
	"context"
	"database/sql"
	"errors"
	"time"

	"github.com/google/uuid"
	"github.com/jmoiron/sqlx"
	"github.com/lib/pq"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/workers"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	pkgerrors "github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/errors"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// ExpiredNotificationItem represents lightweight identifiers for record purging.
type ExpiredNotificationItem struct {
	ID     uuid.UUID `db:"id"`
	UserID uuid.UUID `db:"user_id"`
}

// NotificationRepository handles all structural relational database operations for notifications.
type NotificationRepository struct {
	db *sqlx.DB
}

// NewNotificationRepository creates a new notification repository instance.
func NewNotificationRepository(db *sqlx.DB) *NotificationRepository {
	return &NotificationRepository{
		db: db,
	}
}

// scanRowIntoEntity leverages native sql.Scanner interfaces on your custom domain maps.
func scanRowIntoEntity(rows *sql.Rows, n *entities.Notification) error {
	return rows.Scan(
		&n.ID, &n.UserID, &n.UserType, &n.SourceService, &n.EventType, &n.EventID,
		&n.NotificationType, &n.Title, &n.Message, &n.ShortMessage, &n.Priority, &n.IsCritical,
		&n.Metadata, &n.Actions,
		&n.IsRead, &n.IsArchived, &n.IsDeleted, &n.IsDismissed,
		&n.IsFlagged, &n.IsPinned, &n.ReadAt, &n.DeliveredAt, &n.SeenAt, &n.DismissedAt,
		&n.ArchivedAt, &n.DeletedAt, &n.FlaggedAt, &n.PinnedAt, &n.CreatedAt, &n.ExpiresAt,
		&n.AutoDeleteAt, &n.GroupKey, &n.BatchID, &n.ReferenceID, &n.ReferenceType,
		&n.CreatedBy, &n.UpdatedAt, &n.Version,
	)
}

// Create inserts a new notification with all fields into the notifications table.
func (r *NotificationRepository) Create(ctx context.Context, n *entities.Notification) error {
	return createNotification(ctx, r.db, n)
}

// CreateWithOutbox inserts the notification and its outbox message atomically
// in a single database transaction, guaranteeing the transactional outbox
// pattern: either both records exist or neither does.
func (r *NotificationRepository) CreateWithOutbox(ctx context.Context, n *entities.Notification, msg *entities.OutboxMessage) error {
	tx, err := r.db.BeginTxx(ctx, nil)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "CreateWithOutbox.begin", err)
	}
	defer func() { _ = tx.Rollback() }()

	if err := createNotification(ctx, tx, n); err != nil {
		return err
	}
	if err := createOutboxMessage(ctx, tx, msg); err != nil {
		return err
	}
	if err := tx.Commit(); err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "CreateWithOutbox.commit", err)
	}
	return nil
}

// createNotification performs the notification INSERT against any sqlx.ExtContext
// (database or transaction), enabling atomic multi-write operations.
func createNotification(ctx context.Context, ext sqlx.ExtContext, n *entities.Notification) error {
	query := `
		INSERT INTO notification.notifications (
			id, user_id, user_type, source_service, event_type, event_id,
			notification_type, title, message, short_message, priority, is_critical,
			metadata, actions, is_read, is_archived, is_deleted, is_dismissed,
			is_flagged, is_pinned, created_at, expires_at, auto_delete_at,
			group_key, batch_id, reference_id, reference_type, created_by, version
		) VALUES (
			$1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12,
			$13, $14, $15, $16, $17, $18, $19, $20, $21, $22, $23,
			$24, $25, $26, $27, $28, $29
		)
	`

	_, err := ext.ExecContext(ctx, query,
		n.ID, n.UserID, n.UserType, n.SourceService, n.EventType, n.EventID,
		n.NotificationType, n.Title, n.Message, n.ShortMessage, n.Priority, n.IsCritical,
		n.Metadata, n.Actions,
		n.IsRead, n.IsArchived, n.IsDeleted, n.IsDismissed,
		n.IsFlagged, n.IsPinned, n.CreatedAt, n.ExpiresAt, n.AutoDeleteAt,
		n.GroupKey, n.BatchID, n.ReferenceID, n.ReferenceType, n.CreatedBy, n.Version,
	)
	if err != nil {
		logger.Error("Failed to create notification",
			zap.String("user_id", n.UserID.String()),
			zap.Error(err))
		return pkgerrors.NewInfrastructureError("NotificationRepository", "Create", err)
	}

	logger.Debug("Notification created",
		zap.String("notification_id", n.ID.String()),
		zap.String("user_id", n.UserID.String()))
	return nil
}

// GetByUserID retrieves paginated notifications for a specific user, sorted by priority and date.
func (r *NotificationRepository) GetByUserID(ctx context.Context, userID uuid.UUID, limit, offset int) ([]entities.Notification, int64, error) {
	var total int64
	countQuery := `
		SELECT COUNT(*)
		FROM notification.notifications
		WHERE user_id = $1 AND is_deleted = false AND is_archived = false
	`
	err := r.db.GetContext(ctx, &total, countQuery, userID)
	if err != nil {
		return nil, 0, pkgerrors.NewInfrastructureError("NotificationRepository", "GetByUserID.count", err)
	}

	query := `
		SELECT 
			id, user_id, user_type, source_service, event_type, event_id,
			notification_type, title, message, short_message, priority, is_critical,
			metadata, actions, is_read, is_archived, is_deleted, is_dismissed,
			is_flagged, is_pinned, read_at, delivered_at, seen_at, dismissed_at,
			archived_at, deleted_at, flagged_at, pinned_at, created_at, expires_at,
			auto_delete_at, group_key, batch_id, reference_id, reference_type,
			created_by, updated_at, version
		FROM notification.notifications
		WHERE user_id = $1 AND is_deleted = false AND is_archived = false
		ORDER BY 
			CASE priority
				WHEN 'urgent' THEN 1
				WHEN 'high' THEN 2
				WHEN 'normal' THEN 3
				ELSE 4
			END,
			created_at DESC
		LIMIT $2 OFFSET $3
	`

	rows, err := r.db.DB.QueryContext(ctx, query, userID, limit, offset)
	if err != nil {
		return nil, 0, pkgerrors.NewInfrastructureError("NotificationRepository", "GetByUserID.select", err)
	}
	defer rows.Close()

	var notifications []entities.Notification
	for rows.Next() {
		var n entities.Notification
		if err := scanRowIntoEntity(rows, &n); err != nil {
			return nil, 0, pkgerrors.NewInfrastructureError("NotificationRepository", "GetByUserID.scan", err)
		}
		notifications = append(notifications, n)
	}
	if err := rows.Err(); err != nil {
		return nil, 0, pkgerrors.NewInfrastructureError("NotificationRepository", "GetByUserID.rows", err)
	}

	return notifications, total, nil
}

// GetByID fetches a single notification by ID, scoped to user ID for security.
func (r *NotificationRepository) GetByID(ctx context.Context, id, userID uuid.UUID) (*entities.Notification, error) {
	query := `
		SELECT 
			id, user_id, user_type, source_service, event_type, event_id,
			notification_type, title, message, short_message, priority, is_critical,
			metadata, actions, is_read, is_archived, is_deleted, is_dismissed,
			is_flagged, is_pinned, read_at, delivered_at, seen_at, dismissed_at,
			archived_at, deleted_at, flagged_at, pinned_at, created_at, expires_at,
			auto_delete_at, group_key, batch_id, reference_id, reference_type,
			created_by, updated_at, version
		FROM notification.notifications
		WHERE id = $1 AND user_id = $2 AND is_deleted = false
	`
	rows, err := r.db.DB.QueryContext(ctx, query, id, userID)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("NotificationRepository", "GetByID", err)
	}
	defer rows.Close()

	if !rows.Next() {
		return nil, pkgerrors.NewDomainError("NOTIFICATION_NOT_FOUND", "Notification not found", nil)
	}

	var n entities.Notification
	if err := scanRowIntoEntity(rows, &n); err != nil {
		return nil, pkgerrors.NewInfrastructureError("NotificationRepository", "GetByID.scan", err)
	}
	if err := rows.Err(); err != nil {
		return nil, pkgerrors.NewInfrastructureError("NotificationRepository", "GetByID.rows", err)
	}

	return &n, nil
}

// MarkAsRead marks a notification as read.
func (r *NotificationRepository) MarkAsRead(ctx context.Context, id, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.notifications
		SET is_read = true, read_at = $3, updated_at = $3
		WHERE id = $1 AND user_id = $2 AND is_deleted = false
	`
	result, err := r.db.ExecContext(ctx, query, id, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "MarkAsRead", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("NOTIFICATION_NOT_FOUND", "Notification not found", nil)
	}
	return nil
}

// MarkAsUnread marks a notification as unread.
func (r *NotificationRepository) MarkAsUnread(ctx context.Context, id, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.notifications
		SET is_read = false, read_at = NULL, updated_at = $3
		WHERE id = $1 AND user_id = $2 AND is_deleted = false
	`
	result, err := r.db.ExecContext(ctx, query, id, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "MarkAsUnread", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("NOTIFICATION_NOT_FOUND", "Notification not found", nil)
	}
	return nil
}

// Archive archives a notification.
func (r *NotificationRepository) Archive(ctx context.Context, id, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.notifications
		SET is_archived = true, archived_at = $3, updated_at = $3
		WHERE id = $1 AND user_id = $2 AND is_deleted = false AND is_archived = false
	`
	result, err := r.db.ExecContext(ctx, query, id, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "Archive", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("NOTIFICATION_NOT_FOUND", "Notification not found", nil)
	}
	return nil
}

// RestoreFromArchive restores an archived notification.
func (r *NotificationRepository) RestoreFromArchive(ctx context.Context, id, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.notifications
		SET is_archived = false, archived_at = NULL, updated_at = $3
		WHERE id = $1 AND user_id = $2 AND is_deleted = false AND is_archived = true
	`
	result, err := r.db.ExecContext(ctx, query, id, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "RestoreFromArchive", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("NOTIFICATION_NOT_FOUND", "Notification not found", nil)
	}
	return nil
}

// SoftDelete soft deletes a notification.
func (r *NotificationRepository) SoftDelete(ctx context.Context, id, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.notifications
		SET is_deleted = true, deleted_at = $3, updated_at = $3
		WHERE id = $1 AND user_id = $2 AND is_deleted = false
	`
	result, err := r.db.ExecContext(ctx, query, id, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "SoftDelete", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("NOTIFICATION_NOT_FOUND", "Notification not found", nil)
	}
	return nil
}

// SoftDeleteBatch soft deletes multiple notifications by ID in a single statement.
// Intended for trusted internal workers (e.g. cleanup) where IDs originate from
// the database itself; returns the number of rows updated.
func (r *NotificationRepository) SoftDeleteBatch(ctx context.Context, ids []uuid.UUID) (int64, error) {
	if len(ids) == 0 {
		return 0, nil
	}
	now := time.Now().UTC()
	query := `
		UPDATE notification.notifications
		SET is_deleted = true, deleted_at = $2, updated_at = $2
		WHERE id = ANY($1) AND is_deleted = false
	`
	result, err := r.db.ExecContext(ctx, query, pq.Array(ids), now)
	if err != nil {
		return 0, pkgerrors.NewInfrastructureError("NotificationRepository", "SoftDeleteBatch", err)
	}
	return result.RowsAffected()
}

// Dismiss dismisses a notification.
func (r *NotificationRepository) Dismiss(ctx context.Context, id, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.notifications
		SET is_dismissed = true, dismissed_at = $3, updated_at = $3
		WHERE id = $1 AND user_id = $2 AND is_deleted = false
	`
	result, err := r.db.ExecContext(ctx, query, id, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "Dismiss", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("NOTIFICATION_NOT_FOUND", "Notification not found", nil)
	}
	return nil
}

// Flag flags a notification for follow-up.
func (r *NotificationRepository) Flag(ctx context.Context, id, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.notifications
		SET is_flagged = true, flagged_at = $3, updated_at = $3
		WHERE id = $1 AND user_id = $2 AND is_deleted = false
	`
	result, err := r.db.ExecContext(ctx, query, id, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "Flag", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("NOTIFICATION_NOT_FOUND", "Notification not found", nil)
	}
	return nil
}

// Unflag removes flag from a notification.
func (r *NotificationRepository) Unflag(ctx context.Context, id, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.notifications
		SET is_flagged = false, flagged_at = NULL, updated_at = $3
		WHERE id = $1 AND user_id = $2 AND is_deleted = false
	`
	result, err := r.db.ExecContext(ctx, query, id, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "Unflag", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("NOTIFICATION_NOT_FOUND", "Notification not found", nil)
	}
	return nil
}

// Pin pins a notification to top.
func (r *NotificationRepository) Pin(ctx context.Context, id, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.notifications
		SET is_pinned = true, pinned_at = $3, updated_at = $3
		WHERE id = $1 AND user_id = $2 AND is_deleted = false
	`
	result, err := r.db.ExecContext(ctx, query, id, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "Pin", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("NOTIFICATION_NOT_FOUND", "Notification not found", nil)
	}
	return nil
}

// Unpin removes pin from a notification.
func (r *NotificationRepository) Unpin(ctx context.Context, id, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE notification.notifications
		SET is_pinned = false, pinned_at = NULL, updated_at = $3
		WHERE id = $1 AND user_id = $2 AND is_deleted = false
	`
	result, err := r.db.ExecContext(ctx, query, id, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "Unpin", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("NOTIFICATION_NOT_FOUND", "Notification not found", nil)
	}
	return nil
}

// GetUnreadCount gets unread count using the pre-created view.
func (r *NotificationRepository) GetUnreadCount(ctx context.Context, userID uuid.UUID) (int64, error) {
	var totalUnread int64
	query := `
		SELECT COALESCE(total_unread, 0)
		FROM notification.v_user_unread_notification_counts
		WHERE user_id = $1
	`
	err := r.db.GetContext(ctx, &totalUnread, query, userID)
	if err != nil {
		if errors.Is(err, sql.ErrNoRows) {
			return 0, nil
		}
		return 0, pkgerrors.NewInfrastructureError("NotificationRepository", "GetUnreadCount", err)
	}
	return totalUnread, nil
}

// GetUnreadByUserID retrieves unread, active notifications created since the requested time.
func (r *NotificationRepository) GetUnreadByUserID(ctx context.Context, userID uuid.UUID, since time.Time) ([]entities.Notification, error) {
	query := `
		SELECT
			id, user_id, user_type, source_service, event_type, event_id,
			notification_type, title, message, short_message, priority, is_critical,
			metadata, actions, is_read, is_archived, is_deleted, is_dismissed,
			is_flagged, is_pinned, read_at, delivered_at, seen_at, dismissed_at,
			archived_at, deleted_at, flagged_at, pinned_at, created_at, expires_at,
			auto_delete_at, group_key, batch_id, reference_id, reference_type,
			created_by, updated_at, version
		FROM notification.notifications
		WHERE user_id = $1 AND is_read = false AND is_deleted = false
		  AND is_archived = false AND created_at >= $2
		ORDER BY created_at DESC
	`
	rows, err := r.db.DB.QueryContext(ctx, query, userID, since)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("NotificationRepository", "GetUnreadByUserID", err)
	}
	defer rows.Close()

	var notifications []entities.Notification
	for rows.Next() {
		var notification entities.Notification
		if err := scanRowIntoEntity(rows, &notification); err != nil {
			return nil, pkgerrors.NewInfrastructureError("NotificationRepository", "GetUnreadByUserID.scan", err)
		}
		notifications = append(notifications, notification)
	}
	if err := rows.Err(); err != nil {
		return nil, pkgerrors.NewInfrastructureError("NotificationRepository", "GetUnreadByUserID.rows", err)
	}
	return notifications, nil
}

// GetRecentNotifications gets recent notifications using manual row scanning to protect jsonb targets safely.
func (r *NotificationRepository) GetRecentNotifications(ctx context.Context, userID uuid.UUID, limit int) ([]entities.Notification, error) {
	query := `
		SELECT 
			id, user_id, user_type, source_service, event_type, event_id,
			notification_type, title, message, short_message, priority, is_critical,
			metadata, actions, is_read, is_archived, is_deleted, is_dismissed,
			is_flagged, is_pinned, read_at, delivered_at, seen_at, dismissed_at,
			archived_at, deleted_at, flagged_at, pinned_at, created_at, expires_at,
			auto_delete_at, group_key, batch_id, reference_id, reference_type,
			created_by, updated_at, version
		FROM notification.v_user_recent_notifications
		WHERE user_id = $1
		ORDER BY created_at DESC
		LIMIT $2
	`
	rows, err := r.db.DB.QueryContext(ctx, query, userID, limit)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("NotificationRepository", "GetRecentNotifications", err)
	}
	defer rows.Close()

	var notifications []entities.Notification
	for rows.Next() {
		var n entities.Notification
		if err := scanRowIntoEntity(rows, &n); err != nil {
			return nil, pkgerrors.NewInfrastructureError("NotificationRepository", "GetRecentNotifications.scan", err)
		}
		notifications = append(notifications, n)
	}
	if err := rows.Err(); err != nil {
		return nil, pkgerrors.NewInfrastructureError("NotificationRepository", "GetRecentNotifications.rows", err)
	}
	return notifications, nil
}

// BulkMarkAsRead marks multiple notifications as read in a single query using robust sqlx parsing.
func (r *NotificationRepository) BulkMarkAsRead(ctx context.Context, ids []uuid.UUID, userID uuid.UUID) error {
	if len(ids) == 0 {
		return nil
	}
	now := time.Now().UTC()

	rawQuery := `
		UPDATE notification.notifications
		SET is_read = true, read_at = ?, updated_at = ?
		WHERE user_id = ? AND id IN (?) AND is_deleted = false
	`

	query, args, err := sqlx.In(rawQuery, now, now, userID, ids)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "BulkMarkAsRead.In", err)
	}

	query = r.db.Rebind(query)
	result, err := r.db.ExecContext(ctx, query, args...)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "BulkMarkAsRead.Exec", err)
	}

	rows, _ := result.RowsAffected()
	logger.Info("Bulk marked notifications as read",
		zap.String("user_id", userID.String()),
		zap.Int64("affected_count", rows))
	return nil
}

// BulkSoftDelete soft deletes multiple notifications in a single query using robust sqlx parsing.
func (r *NotificationRepository) BulkSoftDelete(ctx context.Context, ids []uuid.UUID, userID uuid.UUID) error {
	if len(ids) == 0 {
		return nil
	}
	now := time.Now().UTC()

	rawQuery := `
		UPDATE notification.notifications
		SET is_deleted = true, deleted_at = ?, updated_at = ?
		WHERE user_id = ? AND id IN (?) AND is_deleted = false
	`

	query, args, err := sqlx.In(rawQuery, now, now, userID, ids)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "BulkSoftDelete.In", err)
	}

	query = r.db.Rebind(query)
	result, err := r.db.ExecContext(ctx, query, args...)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "BulkSoftDelete.Exec", err)
	}

	rows, _ := result.RowsAffected()
	logger.Info("Bulk soft deleted notifications",
		zap.String("user_id", userID.String()),
		zap.Int64("affected_count", rows))
	return nil
}

// Update updates an existing notification entirely.
func (r *NotificationRepository) Update(ctx context.Context, n *entities.Notification) error {
	now := time.Now().UTC()

	query := `
		UPDATE notification.notifications
		SET 
			title = $3, message = $4, short_message = $5,
			priority = $6, is_critical = $7, metadata = $8, actions = $9,
			is_read = $10, is_archived = $11, is_deleted = $12,
			is_dismissed = $13, is_flagged = $14, is_pinned = $15,
			read_at = $16, delivered_at = $17, seen_at = $18,
			dismissed_at = $19, archived_at = $20, deleted_at = $21,
			flagged_at = $22, pinned_at = $23, updated_at = $24,
			version = version + 1
		WHERE id = $1 AND user_id = $2
	`

	_, err := r.db.ExecContext(ctx, query,
		n.ID, n.UserID,
		n.Title, n.Message, n.ShortMessage,
		n.Priority, n.IsCritical, n.Metadata, n.Actions,
		n.IsRead, n.IsArchived, n.IsDeleted,
		n.IsDismissed, n.IsFlagged, n.IsPinned,
		n.ReadAt, n.DeliveredAt, n.SeenAt,
		n.DismissedAt, n.ArchivedAt, n.DeletedAt,
		n.FlaggedAt, n.PinnedAt, now,
	)
	if err != nil {
		return pkgerrors.NewInfrastructureError("NotificationRepository", "Update", err)
	}
	return nil
}

// GetExpired retrieves notifications with auto_delete_at in the past using sqlx.
// GetExpired retrieves notifications with auto_delete_at in the past using sqlx.
func (r *NotificationRepository) GetExpired(ctx context.Context, beforeTime time.Time) ([]workers.ExpiredNotificationItem, error) {
	query := `
		SELECT id, user_id
		FROM notification.notifications
		WHERE auto_delete_at IS NOT NULL 
		  AND auto_delete_at <= $1 
		  AND is_deleted = false
		LIMIT 1000
	`

	var results []workers.ExpiredNotificationItem
	err := r.db.SelectContext(ctx, &results, query, beforeTime)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("NotificationRepository", "GetExpired", err)
	}
	return results, nil
}