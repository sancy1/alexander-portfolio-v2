// File: internal/infrastructure/repositories/device_repo.go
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

// DeviceRepository handles user device push registry operations.
type DeviceRepository struct {
	db *sqlx.DB
}

// NewDeviceRepository creates a new device repository instance.
func NewDeviceRepository(db *sqlx.DB) *DeviceRepository {
	return &DeviceRepository{
		db: db,
	}
}

// RegisterDevice registers a new user hardware platform or refreshes its operational target push token tokens.
func (r *DeviceRepository) RegisterDevice(ctx context.Context, device *entities.UserDeviceRegistry) error {
	now := time.Now().UTC()
	device.LastActiveAt = &now

	query := `
		INSERT INTO user_device_registry (
			id, user_id, user_type, device_id, device_name, device_type,
			device_model, os_version, app_version, push_token, push_provider,
			last_active_at, is_active, timezone, language, created_at
		) VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14, $15, $16)
		ON CONFLICT (user_id, device_id) DO UPDATE SET
			push_token = EXCLUDED.push_token,
			device_name = EXCLUDED.device_name,
			device_type = EXCLUDED.device_type,
			device_model = EXCLUDED.device_model,
			os_version = EXCLUDED.os_version,
			app_version = EXCLUDED.app_version,
			push_provider = EXCLUDED.push_provider,
			last_active_at = EXCLUDED.last_active_at,
			is_active = EXCLUDED.is_active,
			updated_at = NOW()
	`

	_, err := r.db.ExecContext(ctx, query,
		device.ID, device.UserID, device.UserType, device.DeviceID, device.DeviceName, device.DeviceType,
		device.DeviceModel, device.OSVersion, device.AppVersion, device.PushToken, device.PushProvider,
		device.LastActiveAt, device.IsActive, device.Timezone, device.Language, device.CreatedAt,
	)
	if err != nil {
		return pkgerrors.NewInfrastructureError("DeviceRepository", "RegisterDevice", err)
	}

	logger.Info("Device registered successfully",
		zap.String("user_id", device.UserID.String()),
		zap.String("device_id", device.DeviceID))
	return nil
}

// GetUserDevices retrieves all active physical hardware tokens registered for a target system operator.
func (r *DeviceRepository) GetUserDevices(ctx context.Context, userID uuid.UUID) ([]entities.UserDeviceRegistry, error) {
	query := `
		SELECT 
			id, user_id, user_type, device_id, device_name, device_type,
			device_model, os_version, app_version, push_token, push_provider,
			last_active_at, last_failed_at, is_active, last_known_latitude,
			last_known_longitude, timezone, language, created_at, updated_at
		FROM user_device_registry
		WHERE user_id = $1 AND is_active = true
		ORDER BY last_active_at DESC
	`
	var devices []entities.UserDeviceRegistry
	err := r.db.SelectContext(ctx, &devices, query, userID)
	if err != nil {
		return nil, pkgerrors.NewInfrastructureError("DeviceRepository", "GetUserDevices", err)
	}
	return devices, nil
}

// GetDeviceByID retrieves a specific device registry item matched against unique tenant keys.
func (r *DeviceRepository) GetDeviceByID(ctx context.Context, deviceID string, userID uuid.UUID) (*entities.UserDeviceRegistry, error) {
	query := `
		SELECT 
			id, user_id, user_type, device_id, device_name, device_type,
			device_model, os_version, app_version, push_token, push_provider,
			last_active_at, last_failed_at, is_active, last_known_latitude,
			last_known_longitude, timezone, language, created_at, updated_at
		FROM user_device_registry
		WHERE device_id = $1 AND user_id = $2
	`
	var device entities.UserDeviceRegistry
	err := r.db.GetContext(ctx, &device, query, deviceID, userID)
	if err != nil {
		if err == sql.ErrNoRows {
			return nil, pkgerrors.NewDomainError("DEVICE_NOT_FOUND", "Device not found", nil)
		}
		return nil, pkgerrors.NewInfrastructureError("DeviceRepository", "GetDeviceByID", err)
	}
	return &device, nil
}

// UpdateLastActive updates access tracking telemetry metrics.
func (r *DeviceRepository) UpdateLastActive(ctx context.Context, deviceID string, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE user_device_registry
		SET last_active_at = $3, updated_at = $3
		WHERE device_id = $1 AND user_id = $2
	`
	result, err := r.db.ExecContext(ctx, query, deviceID, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("DeviceRepository", "UpdateLastActive", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("DEVICE_NOT_FOUND", "Device not found", nil)
	}
	return nil
}

// DeactivateDevice handles explicit software logout de-registrations (soft delete).
func (r *DeviceRepository) DeactivateDevice(ctx context.Context, deviceID string, userID uuid.UUID) error {
	query := `
		UPDATE user_device_registry
		SET is_active = false, updated_at = NOW()
		WHERE device_id = $1 AND user_id = $2
	`
	result, err := r.db.ExecContext(ctx, query, deviceID, userID)
	if err != nil {
		return pkgerrors.NewInfrastructureError("DeviceRepository", "DeactivateDevice", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("DEVICE_NOT_FOUND", "Device not found", nil)
	}

	logger.Info("Device deactivated",
		zap.String("user_id", userID.String()),
		zap.String("device_id", deviceID))
	return nil
}

// MarkDeviceFailed flags push tokens invalidated by upstream providers (APNS/FCM).
func (r *DeviceRepository) MarkDeviceFailed(ctx context.Context, deviceID string, userID uuid.UUID) error {
	now := time.Now().UTC()
	query := `
		UPDATE user_device_registry
		SET last_failed_at = $3, is_active = false, updated_at = $3
		WHERE device_id = $1 AND user_id = $2
	`
	result, err := r.db.ExecContext(ctx, query, deviceID, userID, now)
	if err != nil {
		return pkgerrors.NewInfrastructureError("DeviceRepository", "MarkDeviceFailed", err)
	}
	rows, _ := result.RowsAffected()
	if rows == 0 {
		return pkgerrors.NewDomainError("DEVICE_NOT_FOUND", "Device not found", nil)
	}
	return nil
}