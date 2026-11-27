// File: internal/infrastructure/repositories/routing_repo.go
// Purpose: Repository for event routing configuration with explicit schema qualification
// Layer: Infrastructure

package repositories

import (
	"context"
	"database/sql"
	"errors"
	"fmt"

	"github.com/jmoiron/sqlx"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	pkgerrors "github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/errors"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// RoutingRepository handles event routing configuration database operations.
type RoutingRepository struct {
	db *sqlx.DB
}

// NewRoutingRepository creates a new routing repository instance.
func NewRoutingRepository(db *sqlx.DB) *RoutingRepository {
	return &RoutingRepository{
		db: db,
	}
}

// GetByServiceAndEvent retrieves routing configuration by source service and event type.
func (r *RoutingRepository) GetByServiceAndEvent(ctx context.Context, sourceService, eventType string) (*entities.EventRoutingConfig, error) {
	query := `
		SELECT 
			id, source_service, event_type, event_version, notification_type,
			priority, title_template, message_template, short_message_template,
			action_template, metadata_mapping, condition_expression,
			rate_limit_per_user, rate_limit_per_service, delivery_channels,
			require_confirmation, default_expires_days, default_auto_delete_days,
			is_active, is_deprecated, description, example_payload,
			created_at, updated_at, created_by
		FROM notification.event_routing_config
		WHERE source_service = $1 AND event_type = $2 AND is_active = true AND is_deprecated = false
	`
	var config entities.EventRoutingConfig
	err := r.db.GetContext(ctx, &config, query, sourceService, eventType)
	if err != nil {
		if errors.Is(err, sql.ErrNoRows) {
			return nil, pkgerrors.NewDomainError(
				"ROUTING_NOT_FOUND",
				fmt.Sprintf("No routing configuration found for %s.%s", sourceService, eventType),
				nil,
			)
		}
		return nil, pkgerrors.NewInfrastructureError("RoutingRepository", "GetByServiceAndEvent", err)
	}

	logger.Debug("Routing config retrieved",
		zap.String("source_service", sourceService),
		zap.String("event_type", eventType),
		zap.String("notification_type", config.NotificationType))
	return &config, nil
}

// GetAllActive retrieves all active routing configurations.
func (r *RoutingRepository) GetAllActive(ctx context.Context) ([]entities.EventRoutingConfig, error) {
	query := `
		SELECT 
			id, source_service, event_type, event_version, notification_type,
			priority, title_template, message_template, short_message_template,
			action_template, metadata_mapping, condition_expression,
			rate_limit_per_user, rate_limit_per_service, delivery_channels,
			require_confirmation, default_expires_days, default_auto_delete_days,
			is_active, is_deprecated, description, example_payload,
			created_at, updated_at, created_by
		FROM notification.event_routing_config
		WHERE is_active = true AND is_deprecated = false
		ORDER BY source_service, event_type
	`
	var configs []entities.EventRoutingConfig
	err := r.db.SelectContext(ctx, &configs, query)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("RoutingRepository", "GetAllActive", err)
	}
	return configs, nil
}

// GetByNotificationType retrieves routing configs by notification type.
func (r *RoutingRepository) GetByNotificationType(ctx context.Context, notificationType string) ([]entities.EventRoutingConfig, error) {
	query := `
		SELECT 
			id, source_service, event_type, event_version, notification_type,
			priority, title_template, message_template, short_message_template,
			action_template, metadata_mapping, condition_expression,
			rate_limit_per_user, rate_limit_per_service, delivery_channels,
			require_confirmation, default_expires_days, default_auto_delete_days,
			is_active, is_deprecated, description, example_payload,
			created_at, updated_at, created_by
		FROM notification.event_routing_config
		WHERE notification_type = $1 AND is_active = true
	`
	var configs []entities.EventRoutingConfig
	err := r.db.SelectContext(ctx, &configs, query, notificationType)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("RoutingRepository", "GetByNotificationType", err)
	}
	return configs, nil
}