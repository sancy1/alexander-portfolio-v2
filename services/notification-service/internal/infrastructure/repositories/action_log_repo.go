// File: internal/infrastructure/repositories/action_log_repo.go
package repositories

import (
	"context"
	"encoding/json"
	"time"

	"github.com/google/uuid"
	"github.com/jmoiron/sqlx"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	pkgerrors "github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/errors"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// ActionLogRepository handles notification user action audit logging database operations.
type ActionLogRepository struct {
	db *sqlx.DB
}

// NewActionLogRepository creates a new action log repository instance.
func NewActionLogRepository(db *sqlx.DB) *ActionLogRepository {
	return &ActionLogRepository{
		db: db,
	}
}

// LogAction inserts an un-alterable tracking record capture details regarding interaction state changes.
func (r *ActionLogRepository) LogAction(
	ctx context.Context,
	notificationID, userID uuid.UUID,
	userType, action, source string,
	previousState, newState map[string]interface{},
	ipAddress, userAgent, sessionID, requestID, channel *string,
) error {
	actionDetailsJSON, _ := json.Marshal(map[string]interface{}{
		"timestamp": time.Now().UTC(),
		"action":    action,
	})

	previousStateJSON, _ := json.Marshal(previousState)
	newStateJSON, _ := json.Marshal(newState)

	query := `
		INSERT INTO notification_user_actions_log (
			notification_id, user_id, user_type, action, action_details,
			previous_state, new_state, source, channel, ip_address,
			user_agent, session_id, request_id, created_at
		) VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14)
	`

	_, err := r.db.ExecContext(ctx, query,
		notificationID, userID, userType, action, actionDetailsJSON,
		previousStateJSON, newStateJSON, source, channel,
		ipAddress, userAgent, sessionID, requestID, time.Now().UTC(),
	)
	if err != nil {
		return pkgerrors.NewInfrastructureError("ActionLogRepository", "LogAction", err)
	}

	logger.Debug("Action logged successfully",
		zap.String("notification_id", notificationID.String()),
		zap.String("user_id", userID.String()),
		zap.String("action", action))
	return nil
}

// GetActionHistory reads all linear audit transitions tracked against a single notification target.
func (r *ActionLogRepository) GetActionHistory(ctx context.Context, notificationID uuid.UUID) ([]entities.NotificationActionLog, error) {
	query := `
		SELECT 
			id, notification_id, user_id, user_type, action, action_details,
			previous_state, new_state, source, channel, ip_address,
			user_agent, session_id, request_id, created_at
		FROM notification_user_actions_log
		WHERE notification_id = $1
		ORDER BY created_at DESC
	`
	var logs []entities.NotificationActionLog
	err := r.db.SelectContext(ctx, &logs, query, notificationID)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("ActionLogRepository", "GetActionHistory", err)
	}
	return logs, nil
}

// GetUserActions provides historical security tracking access with precise sliding window total counts.
func (r *ActionLogRepository) GetUserActions(
	ctx context.Context,
	userID uuid.UUID,
	startDate, endDate time.Time,
	limit, offset int,
) ([]entities.NotificationActionLog, int64, error) {
	var total int64
	countQuery := `
		SELECT COUNT(*)
		FROM notification_user_actions_log
		WHERE user_id = $1 AND created_at BETWEEN $2 AND $3
	`
	err := r.db.GetContext(ctx, &total, countQuery, userID, startDate, endDate)
	if err != nil {
		return nil, 0, pkgerrors.NewInfrastructureError("ActionLogRepository", "GetUserActions.count", err)
	}

	query := `
		SELECT 
			id, notification_id, user_id, user_type, action, action_details,
			previous_state, new_state, source, channel, ip_address,
			user_agent, session_id, request_id, created_at
		FROM notification_user_actions_log
		WHERE user_id = $1 AND created_at BETWEEN $2 AND $3
		ORDER BY created_at DESC
		LIMIT $4 OFFSET $5
	`
	var logs []entities.NotificationActionLog
	err = r.db.SelectContext(ctx, &logs, query, userID, startDate, endDate, limit, offset)
	if err != nil {
		return nil, 0, pkgerrors.NewInfrastructureError("ActionLogRepository", "GetUserActions.select", err)
	}
	return logs, total, nil
}