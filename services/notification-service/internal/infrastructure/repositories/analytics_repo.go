// File: internal/infrastructure/repositories/analytics_repo.go
package repositories

import (
	"context"
	"fmt"
	"time"

	"github.com/google/uuid"

	"github.com/jmoiron/sqlx"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	pkgerrors "github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/errors"
)

// AnalyticsRepository handles notification analytics operational aggregation.
type AnalyticsRepository struct {
	db *sqlx.DB
}

// NewAnalyticsRepository creates a new analytics repository instance.
func NewAnalyticsRepository(db *sqlx.DB) *AnalyticsRepository {
	return &AnalyticsRepository{
		db: db,
	}
}

// GetUserAnalytics retrieves daily aggregated notification metrics scoped down to a single user using sqlx
func (r *AnalyticsRepository) GetUserAnalytics(ctx context.Context, userID uuid.UUID, startDate, endDate time.Time) ([]entities.NotificationAnalyticsDaily, error) {
	var analytics []entities.NotificationAnalyticsDaily

	query := `
		SELECT
			0 AS id,
			DATE(created_at) AS analytics_date,
			source_service,
			notification_type,
			user_type,
			COUNT(*) AS total_sent,
			COUNT(*) FILTER (WHERE delivered_at IS NOT NULL) AS total_delivered,
			COUNT(*) FILTER (WHERE is_read = true) AS total_read,
			0 AS total_clicked,
			COUNT(*) FILTER (WHERE is_dismissed = true) AS total_dismissed,
			COUNT(*) FILTER (WHERE is_archived = true) AS total_archived,
			COUNT(*) FILTER (WHERE is_deleted = true) AS total_deleted,
			1 AS unique_users_reached,
			COUNT(*) FILTER (WHERE is_read = true) AS unique_users_read,
			NULL::double precision AS read_rate,
			NULL::double precision AS click_through_rate,
			NULL::integer AS avg_time_to_read_seconds,
			NULL::integer AS avg_time_to_dismiss_seconds,
			0 AS in_app_count,
			0 AS email_count,
			0 AS push_count,
			0 AS sms_count,
			MAX(created_at) AS created_at
		FROM notifications
		WHERE user_id = $1
		  AND created_at >= $2::date
		  AND created_at < ($3::date + INTERVAL '1 day')
		GROUP BY DATE(created_at), source_service, notification_type, user_type
		ORDER BY analytics_date DESC
	`

	// Using SelectContext to safely execute the query with context and bind parameter fields
	err := r.db.SelectContext(ctx, &analytics, query, userID, startDate, endDate)
	if err != nil {
		return nil, err
	}

	return analytics, nil
}

// IncrementDailyCounters atomic-updates dynamic telemetry counters using PostgreSQL Upsert syntax.
func (r *AnalyticsRepository) IncrementDailyCounters(
	ctx context.Context,
	date time.Time,
	sourceService, notificationType, userType *string,
	field string,
) error {
	var setClause string
	switch field {
	case "total_sent":
		setClause = "total_sent = total_sent + 1"
	case "total_delivered":
		setClause = "total_delivered = total_delivered + 1"
	case "total_read":
		setClause = "total_read = total_read + 1"
	case "total_clicked":
		setClause = "total_clicked = total_clicked + 1"
	case "total_dismissed":
		setClause = "total_dismissed = total_dismissed + 1"
	case "total_archived":
		setClause = "total_archived = total_archived + 1"
	case "total_deleted":
		setClause = "total_deleted = total_deleted + 1"
	case "in_app_count":
		setClause = "in_app_count = in_app_count + 1"
	case "email_count":
		setClause = "email_count = email_count + 1"
	case "push_count":
		setClause = "push_count = push_count + 1"
	case "sms_count":
		setClause = "sms_count = sms_count + 1"
	default:
		return nil
	}

	query := `
		INSERT INTO notification_analytics_daily (
			analytics_date, source_service, notification_type, user_type,
			created_at
		) VALUES ($1, $2, $3, $4, $5)
		ON CONFLICT (analytics_date, source_service, notification_type, user_type) DO UPDATE
		SET ` + setClause + `
	`
	_, err := r.db.ExecContext(ctx, query,
		date.Format("2006-01-02"), sourceService, notificationType, userType, time.Now().UTC(),
	)
	if err != nil {
		return pkgerrors.NewInfrastructureError("AnalyticsRepository", "IncrementDailyCounters", err)
	}
	return nil
}

// GetDailyAnalytics retrieves metrics filtered through dynamic, positional-safe positional arguments.
func (r *AnalyticsRepository) GetDailyAnalytics(
	ctx context.Context,
	startDate, endDate time.Time,
	sourceService, notificationType, userType *string,
) ([]entities.NotificationAnalyticsDaily, error) {
	query := `
		SELECT 
			id, analytics_date, source_service, notification_type, user_type,
			total_sent, total_delivered, total_read, total_clicked,
			total_dismissed, total_archived, total_deleted,
			unique_users_reached, unique_users_read, read_rate, click_through_rate,
			avg_time_to_read_seconds, avg_time_to_dismiss_seconds,
			in_app_count, email_count, push_count, sms_count, created_at
		FROM notification_analytics_daily
		WHERE analytics_date BETWEEN $1 AND $2
	`
	args := []interface{}{startDate.Format("2006-01-02"), endDate.Format("2006-01-02")}

	if sourceService != nil {
		query += fmt.Sprintf(" AND source_service = $%d", len(args)+1)
		args = append(args, *sourceService)
	}
	if notificationType != nil {
		query += fmt.Sprintf(" AND notification_type = $%d", len(args)+1)
		args = append(args, *notificationType)
	}
	if userType != nil {
		query += fmt.Sprintf(" AND user_type = $%d", len(args)+1)
		args = append(args, *userType)
	}

	query += " ORDER BY analytics_date DESC"

	var analytics []entities.NotificationAnalyticsDaily
	err := r.db.SelectContext(ctx, &analytics, query, args...)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("AnalyticsRepository", "GetDailyAnalytics", err)
	}
	return analytics, nil
}

// UpdateUniqueUsers scans platform logs to cache user unique identity counts.
func (r *AnalyticsRepository) UpdateUniqueUsers(ctx context.Context, date time.Time) error {
	query := `
		UPDATE notification_analytics_daily
		SET unique_users_reached = (
			SELECT COUNT(DISTINCT user_id) FROM notifications
			WHERE DATE(created_at) = DATE($1)
		)
		WHERE analytics_date = DATE($1)
	`
	_, err := r.db.ExecContext(ctx, query, date.Format("2006-01-02"))
	if err != nil {
		return pkgerrors.NewInfrastructureError("AnalyticsRepository", "UpdateUniqueUsers", err)
	}
	return nil
}

// CalculateReadRates runs aggregate math structures over sliding system windows.
func (r *AnalyticsRepository) CalculateReadRates(ctx context.Context, date time.Time) error {
	query := `
		UPDATE notification_analytics_daily
		SET 
			read_rate = CASE 
				WHEN total_delivered > 0 THEN (total_read::float / total_delivered) * 100 
				ELSE NULL 
			END,
			click_through_rate = CASE 
				WHEN total_read > 0 THEN (total_clicked::float / total_read) * 100 
				ELSE NULL 
			END,
			avg_time_to_read_seconds = COALESCE((
				SELECT AVG(EXTRACT(EPOCH FROM (read_at - created_at))) 
				FROM notifications 
				WHERE read_at IS NOT NULL AND DATE(created_at) = DATE($1)
			), 0)
		WHERE analytics_date = DATE($1)
	`
	_, err := r.db.ExecContext(ctx, query, date.Format("2006-01-02"))
	if err != nil {
		return pkgerrors.NewInfrastructureError("AnalyticsRepository", "CalculateReadRates", err)
	}
	return nil
}

// ============================================================================
// Cron Data Aggregation Pipelines
// ============================================================================

// AggregateDaily aggregates notification data for a specific date
func (r *AnalyticsRepository) AggregateDaily(ctx context.Context, date time.Time) error {
	query := `
		INSERT INTO notification_analytics_daily (
			analytics_date, source_service, notification_type, user_type,
			total_sent, total_delivered, total_read, total_clicked,
			total_dismissed, total_archived, total_deleted,
			in_app_count, email_count, push_count, sms_count, created_at
		)
		SELECT 
			DATE(created_at) as analytics_date,
			source_service,
			notification_type,
			user_type,
			COUNT(*) as total_sent,
			COUNT(*) FILTER (WHERE delivered_at IS NOT NULL) as total_delivered,
			COUNT(*) FILTER (WHERE is_read = true) as total_read,
			COUNT(*) FILTER (WHERE is_clicked = true) as total_clicked,
			COUNT(*) FILTER (WHERE is_dismissed = true) as total_dismissed,
			COUNT(*) FILTER (WHERE is_archived = true) as total_archived,
			COUNT(*) FILTER (WHERE is_deleted = true) as total_deleted,
			COUNT(*) FILTER (WHERE 'in_app' = ANY(delivery_channels)) as in_app_count,
			COUNT(*) FILTER (WHERE 'email' = ANY(delivery_channels)) as email_count,
			COUNT(*) FILTER (WHERE 'push' = ANY(delivery_channels)) as push_count,
			COUNT(*) FILTER (WHERE 'sms' = ANY(delivery_channels)) as sms_count,
			NOW()
		FROM notifications
		WHERE DATE(created_at) = DATE($1)
		GROUP BY DATE(created_at), source_service, notification_type, user_type
		ON CONFLICT (analytics_date, source_service, notification_type, user_type) DO UPDATE SET
			total_sent = EXCLUDED.total_sent,
			total_delivered = EXCLUDED.total_delivered,
			total_read = EXCLUDED.total_read,
			total_clicked = EXCLUDED.total_clicked,
			total_dismissed = EXCLUDED.total_dismissed,
			total_archived = EXCLUDED.total_archived,
			total_deleted = EXCLUDED.total_deleted,
			in_app_count = EXCLUDED.in_app_count,
			email_count = EXCLUDED.email_count,
			push_count = EXCLUDED.push_count,
			sms_count = EXCLUDED.sms_count,
			updated_at = NOW()
	`

	_, err := r.db.ExecContext(ctx, query, date.Format("2006-01-02"))
	if err != nil {
		return pkgerrors.NewInfrastructureError("AnalyticsRepository", "AggregateDaily", err)
	}

	return nil
}
