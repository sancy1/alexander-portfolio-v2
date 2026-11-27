// File: internal/infrastructure/repositories/preference_repo.go
// Purpose: Repository for user notification preferences with explicit schema qualification
// Layer: Infrastructure

package repositories

import (
	"context"
	"database/sql"
	"time"

	"github.com/google/uuid"
	"github.com/jmoiron/sqlx"
	"github.com/lib/pq"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	pkgerrors "github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/errors"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// PreferenceRepository handles user notification preference database infrastructure operations.
type PreferenceRepository struct {
	db *sqlx.DB
}

// NewPreferenceRepository creates a new preference repository instance.
func NewPreferenceRepository(db *sqlx.DB) *PreferenceRepository {
	return &PreferenceRepository{
		db: db,
	}
}

// GetByUserID retrieves preferences for a user, returning smart entity defaults if no records are found.
func (r *PreferenceRepository) GetByUserID(ctx context.Context, userID uuid.UUID) (*entities.UserNotificationPreference, error) {
	query := `
		SELECT 
			id, user_id, user_type, in_app_enabled, email_enabled, push_enabled,
			sms_enabled, webhook_enabled, email_address, phone_number, webhook_url,
			muted_services, muted_notification_types, muted_priorities,
			quiet_hours_enabled, quiet_hours_start, quiet_hours_end, quiet_hours_timezone,
			digest_enabled, digest_frequency, digest_time, last_digest_sent_at,
			auto_delete_enabled, auto_delete_days, auto_delete_read_only, auto_archive_read_days,
			email_batch_enabled, email_batch_interval_hours,
			push_sound_enabled, push_badge_enabled,
			default_page_size, sort_order, group_by_service,
			unsubscribe_token, unsubscribe_all,
			created_at, updated_at, last_updated_by
		FROM notification.user_notification_preferences
		WHERE user_id = $1
	`
	var prefs entities.UserNotificationPreference
	err := r.db.GetContext(ctx, &prefs, query, userID)
	if err != nil {
		if err == sql.ErrNoRows {
			logger.Debug("No preferences found, returning defaults",
				zap.String("user_id", userID.String()))
			return entities.DefaultPreferences(userID, "user"), nil
		}
		return nil, pkgerrors.NewInfrastructureError("PreferenceRepository", "GetByUserID", err)
	}
	return &prefs, nil
}

// Upsert creates or replaces user preferences utilizing PostgreSQL conflict semantics.
// Upsert creates or replaces user preferences utilizing PostgreSQL conflict semantics.
func (r *PreferenceRepository) Upsert(ctx context.Context, prefs *entities.UserNotificationPreference) error {
	now := time.Now().UTC()
	prefs.UpdatedAt = &now // Note the & symbol

	if prefs.ID == uuid.Nil {
		prefs.ID = uuid.New()
	}
	if prefs.CreatedAt.IsZero() {
		prefs.CreatedAt = now
	}

	query := `
		INSERT INTO notification.user_notification_preferences (
			id, user_id, user_type, in_app_enabled, email_enabled, push_enabled,
			sms_enabled, webhook_enabled, email_address, phone_number, webhook_url,
			muted_services, muted_notification_types, muted_priorities,
			quiet_hours_enabled, quiet_hours_start, quiet_hours_end, quiet_hours_timezone,
			digest_enabled, digest_frequency, digest_time,
			auto_delete_enabled, auto_delete_days, auto_delete_read_only, auto_archive_read_days,
			email_batch_enabled, email_batch_interval_hours,
			push_sound_enabled, push_badge_enabled,
			default_page_size, sort_order, group_by_service,
			unsubscribe_token, unsubscribe_all,
			created_at, updated_at, last_updated_by
		) VALUES (
			$1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, 
			$12, $13, $14, $15, $16, $17, $18, $19, $20, $21, 
			$22, $23, $24, $25, $26, $27, $28, $29, $30, $31, 
			$32, $33, $34, $35, $36, $37
		)
		ON CONFLICT (user_id) DO UPDATE SET
			user_type = EXCLUDED.user_type,
			in_app_enabled = EXCLUDED.in_app_enabled,
			email_enabled = EXCLUDED.email_enabled,
			push_enabled = EXCLUDED.push_enabled,
			sms_enabled = EXCLUDED.sms_enabled,
			webhook_enabled = EXCLUDED.webhook_enabled,
			email_address = EXCLUDED.email_address,
			phone_number = EXCLUDED.phone_number,
			webhook_url = EXCLUDED.webhook_url,
			muted_services = EXCLUDED.muted_services,
			muted_notification_types = EXCLUDED.muted_notification_types,
			muted_priorities = EXCLUDED.muted_priorities,
			quiet_hours_enabled = EXCLUDED.quiet_hours_enabled,
			quiet_hours_start = EXCLUDED.quiet_hours_start,
			quiet_hours_end = EXCLUDED.quiet_hours_end,
			quiet_hours_timezone = EXCLUDED.quiet_hours_timezone,
			digest_enabled = EXCLUDED.digest_enabled,
			digest_frequency = EXCLUDED.digest_frequency,
			digest_time = EXCLUDED.digest_time,
			auto_delete_enabled = EXCLUDED.auto_delete_enabled,
			auto_delete_days = EXCLUDED.auto_delete_days,
			auto_delete_read_only = EXCLUDED.auto_delete_read_only,
			auto_archive_read_days = EXCLUDED.auto_archive_read_days,
			email_batch_enabled = EXCLUDED.email_batch_enabled,
			email_batch_interval_hours = EXCLUDED.email_batch_interval_hours,
			push_sound_enabled = EXCLUDED.push_sound_enabled,
			push_badge_enabled = EXCLUDED.push_badge_enabled,
			default_page_size = EXCLUDED.default_page_size,
			sort_order = EXCLUDED.sort_order,
			group_by_service = EXCLUDED.group_by_service,
			unsubscribe_token = EXCLUDED.unsubscribe_token,
			unsubscribe_all = EXCLUDED.unsubscribe_all,
			updated_at = EXCLUDED.updated_at,
			last_updated_by = EXCLUDED.last_updated_by
	`

	_, err := r.db.ExecContext(ctx, query,
		prefs.ID, prefs.UserID, prefs.UserType,
		prefs.InAppEnabled, prefs.EmailEnabled, prefs.PushEnabled,
		prefs.SMSEnabled, prefs.WebhookEnabled, prefs.EmailAddress, prefs.PhoneNumber, prefs.WebhookURL,
		pq.Array(prefs.MutedServices), pq.Array(prefs.MutedNotificationTypes), pq.Array(prefs.MutedPriorities),
		prefs.QuietHoursEnabled, prefs.QuietHoursStart, prefs.QuietHoursEnd, prefs.QuietHoursTimezone,
		prefs.DigestEnabled, prefs.DigestFrequency, prefs.DigestTime,
		prefs.AutoDeleteEnabled, prefs.AutoDeleteDays, prefs.AutoDeleteReadOnly, prefs.AutoArchiveReadDays,
		prefs.EmailBatchEnabled, prefs.EmailBatchIntervalHours,
		prefs.PushSoundEnabled, prefs.PushBadgeEnabled,
		prefs.DefaultPageSize, prefs.SortOrder, prefs.GroupByService,
		prefs.UnsubscribeToken, prefs.UnsubscribeAll,
		prefs.CreatedAt, prefs.UpdatedAt, prefs.LastUpdatedBy,
	)
	if err != nil {
		return pkgerrors.NewInfrastructureError("PreferenceRepository", "Upsert", err)
	}

	logger.Debug("User preferences upserted", zap.String("user_id", prefs.UserID.String()))
	return nil
}

// IsServiceMuted checks if a specific service identifier is muted for the target user.
func (r *PreferenceRepository) IsServiceMuted(ctx context.Context, userID uuid.UUID, service string) (bool, error) {
	var muted bool
	query := `SELECT COALESCE(($1 = ANY(muted_services)), false) FROM notification.user_notification_preferences WHERE user_id = $2`
	err := r.db.GetContext(ctx, &muted, query, service, userID)
	if err != nil {
		if err == sql.ErrNoRows {
			return false, nil
		}
		return false, pkgerrors.NewInfrastructureError("PreferenceRepository", "IsServiceMuted", err)
	}
	return muted, nil
}

// IsNotificationTypeMuted checks if a precise notification type string token is muted.
func (r *PreferenceRepository) IsNotificationTypeMuted(ctx context.Context, userID uuid.UUID, notifType string) (bool, error) {
	var muted bool
	query := `SELECT COALESCE(($1 = ANY(muted_notification_types)), false) FROM notification.user_notification_preferences WHERE user_id = $2`
	err := r.db.GetContext(ctx, &muted, query, notifType, userID)
	if err != nil {
		if err == sql.ErrNoRows {
			return false, nil
		}
		return false, pkgerrors.NewInfrastructureError("PreferenceRepository", "IsNotificationTypeMuted", err)
	}
	return muted, nil
}

// IsPriorityMuted checks if a particular standard priority token is explicitly blacklisted.
func (r *PreferenceRepository) IsPriorityMuted(ctx context.Context, userID uuid.UUID, priority string) (bool, error) {
	var muted bool
	query := `SELECT COALESCE(($1 = ANY(muted_priorities)), false) FROM notification.user_notification_preferences WHERE user_id = $2`
	err := r.db.GetContext(ctx, &muted, query, priority, userID)
	if err != nil {
		if err == sql.ErrNoRows {
			return false, nil
		}
		return false, pkgerrors.NewInfrastructureError("PreferenceRepository", "IsPriorityMuted", err)
	}
	return muted, nil
}

// AreQuietHoursActive verifies if the current system operational window collides with a user's quiet range.
func (r *PreferenceRepository) AreQuietHoursActive(ctx context.Context, userID uuid.UUID) (bool, error) {
	var active bool
	query := `
		SELECT 
			COALESCE((quiet_hours_enabled AND 
			CURRENT_TIME AT TIME ZONE quiet_hours_timezone BETWEEN 
			quiet_hours_start AND quiet_hours_end), false)
		FROM notification.user_notification_preferences
		WHERE user_id = $1 AND quiet_hours_enabled = true
	`
	err := r.db.GetContext(ctx, &active, query, userID)
	if err != nil {
		if err == sql.ErrNoRows {
			return false, nil
		}
		return false, pkgerrors.NewInfrastructureError("PreferenceRepository", "AreQuietHoursActive", err)
	}
	return active, nil
}

// UpdateLastDigestSentAt handles strict audit trail tracking for batch schedules.
func (r *PreferenceRepository) UpdateLastDigestSentAt(ctx context.Context, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `UPDATE notification.user_notification_preferences SET last_digest_sent_at = $2 WHERE user_id = $1`
	result, err := r.db.ExecContext(ctx, query, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("PreferenceRepository", "UpdateLastDigestSentAt", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		defaultPrefs := entities.DefaultPreferences(userID, "user")
		return r.Upsert(ctx, defaultPrefs)
	}
	return nil
}

// GetUsersWithDigestEnabled retrieves users who have digest enabled for a specific frequency using sqlx.
func (r *PreferenceRepository) GetUsersWithDigestEnabled(ctx context.Context, frequency string) ([]struct {
	UserID     uuid.UUID `db:"user_id"`
	UserType   string    `db:"user_type"`
	DigestTime string    `db:"digest_time"`
}, error) {
	query := `
		SELECT user_id, user_type, digest_time
		FROM notification.user_notification_preferences
		WHERE digest_enabled = true AND digest_frequency = $1
	`

	var results []struct {
		UserID     uuid.UUID `db:"user_id"`
		UserType   string    `db:"user_type"`
		DigestTime string    `db:"digest_time"`
	}

	err := r.db.SelectContext(ctx, &results, query, frequency)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("PreferenceRepository", "GetUsersWithDigestEnabled", err)
	}

	return results, nil
}