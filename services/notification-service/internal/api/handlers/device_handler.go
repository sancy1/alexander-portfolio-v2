// File: internal/api/handlers/device_handler.go
package handlers

import (
	"context"
	"net/http"
	"time"

	"github.com/gin-gonic/gin"
	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/api/validators"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/dto"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// DeviceRepositoryInterface defines device data access
type DeviceRepositoryInterface interface {
	RegisterDevice(ctx context.Context, device *entities.UserDeviceRegistry) error
	GetUserDevices(ctx context.Context, userID uuid.UUID) ([]entities.UserDeviceRegistry, error)
	GetDeviceByID(ctx context.Context, deviceID string, userID uuid.UUID) (*entities.UserDeviceRegistry, error)
	UpdateLastActive(ctx context.Context, deviceID string, userID uuid.UUID) error
	DeactivateDevice(ctx context.Context, deviceID string, userID uuid.UUID) error
	MarkDeviceFailed(ctx context.Context, deviceID string, userID uuid.UUID) error
}

// DeviceHandler handles device registration HTTP requests
type DeviceHandler struct {
	repo DeviceRepositoryInterface
}

// NewDeviceHandler creates a new device handler
func NewDeviceHandler(repo DeviceRepositoryInterface) *DeviceHandler {
	return &DeviceHandler{repo: repo}
}

// getUserID extracts the verified user identity from Gin context safely
func (h *DeviceHandler) getUserID(c *gin.Context) (uuid.UUID, bool) {
	val, exists := c.Get("userID")
	if !exists {
		c.JSON(http.StatusUnauthorized, gin.H{"error": "unauthorized", "message": "User context identity missing"})
		return uuid.Nil, false
	}
	userID, ok := val.(uuid.UUID)
	if !ok {
		c.JSON(http.StatusUnauthorized, gin.H{"error": "unauthorized", "message": "Invalid user identity structure format"})
		return uuid.Nil, false
	}
	return userID, true
}

// convertToDTO converts entity to DTO
func (h *DeviceHandler) convertToDTO(device *entities.UserDeviceRegistry) *dto.DeviceResponseDTO {
	var lastActiveStr *string
	if device.LastActiveAt != nil {
		s := device.LastActiveAt.Format(time.RFC3339)
		lastActiveStr = &s
	}
	return &dto.DeviceResponseDTO{
		ID:           device.ID,
		UserID:       device.UserID,
		DeviceID:     device.DeviceID,
		DeviceName:   device.DeviceName,
		DeviceType:   device.DeviceType,
		DeviceModel:  device.DeviceModel,
		OSVersion:    device.OSVersion,
		AppVersion:   device.AppVersion,
		PushProvider: device.PushProvider,
		IsActive:     device.IsActive,
		LastActiveAt: lastActiveStr,
		CreatedAt:    device.CreatedAt.Format(time.RFC3339),
	}
}

// ============================================================================
// 1. POST /api/v1/devices/register - Register device for push notifications
// ============================================================================
// @Summary Register a push notification device
// @Tags Devices
// @Security BearerAuth
// @Param body body dto.RegisterDeviceRequest true "Device registration"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/devices/register [post]
func (h *DeviceHandler) RegisterDevice(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	userType := c.GetString("userType")
	if userType == "" {
		userType = "user" // Default fallback type safely
	}

	var req dto.RegisterDeviceRequest
	if !validators.BindAndValidate(c, &req) {
		return
	}

	device := &entities.UserDeviceRegistry{
		ID:           uuid.New(),
		UserID:       userID,
		UserType:     userType,
		DeviceID:     req.DeviceID,
		DeviceName:   req.DeviceName,
		DeviceType:   req.DeviceType,
		DeviceModel:  req.DeviceModel,
		OSVersion:    req.OSVersion,
		AppVersion:   req.AppVersion,
		PushToken:    req.PushToken,
		PushProvider: req.PushProvider,
		IsActive:     true,
		Timezone:     req.Timezone,
		Language:     req.Language,
		CreatedAt:    time.Now().UTC(),
	}

	if err := h.repo.RegisterDevice(c.Request.Context(), device); err != nil {
		logger.Error("Failed to register device", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to register device",
		})
		return
	}

	c.JSON(http.StatusOK, gin.H{
		"message":     "Device registered successfully",
		"device_id":   device.DeviceID,
		"device_name": device.DeviceName,
	})
}

// ============================================================================
// 2. GET /api/v1/devices - Get user's active devices
// ============================================================================
// @Summary List the current user's devices
// @Tags Devices
// @Security BearerAuth
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/devices [get]
func (h *DeviceHandler) GetUserDevices(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	devices, err := h.repo.GetUserDevices(c.Request.Context(), userID)
	if err != nil {
		logger.Error("Failed to get user devices", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve devices",
		})
		return
	}

	items := make([]dto.DeviceResponseDTO, len(devices))
	for i, d := range devices {
		items[i] = *h.convertToDTO(&d)
	}

	c.JSON(http.StatusOK, gin.H{
		"devices": items,
		"count":   len(items),
	})
}

// ============================================================================
// 3. DELETE /api/v1/devices/:device_id - Unregister device
// ============================================================================
// @Summary Unregister a device
// @Tags Devices
// @Security BearerAuth
// @Param device_id path string true "Device identifier"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/devices/{device_id} [delete]
func (h *DeviceHandler) UnregisterDevice(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	deviceID := c.Param("device_id")
	if deviceID == "" {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "invalid_request",
			"message": "Device ID is required",
		})
		return
	}

	if err := h.repo.DeactivateDevice(c.Request.Context(), deviceID, userID); err != nil {
		logger.Error("Failed to unregister device", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to unregister device",
		})
		return
	}

	c.JSON(http.StatusOK, gin.H{
		"message":   "Device unregistered successfully",
		"device_id": deviceID,
	})
}

// ============================================================================
// 4. PATCH /api/v1/devices/:device_id/last-active - Update last active timestamp
// ============================================================================
// @Summary Update device activity timestamp
// @Tags Devices
// @Security BearerAuth
// @Param device_id path string true "Device identifier"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/devices/{device_id}/last-active [patch]
func (h *DeviceHandler) UpdateLastActive(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	deviceID := c.Param("device_id")
	if deviceID == "" {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "invalid_request",
			"message": "Device ID is required",
		})
		return
	}

	if err := h.repo.UpdateLastActive(c.Request.Context(), deviceID, userID); err != nil {
		logger.Error("Failed to update last active", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to update last active timestamp",
		})
		return
	}

	c.JSON(http.StatusOK, gin.H{
		"message":   "Last active timestamp updated",
		"device_id": deviceID,
	})
}
