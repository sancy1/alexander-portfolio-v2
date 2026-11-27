// File: internal/api/handlers/preference_handler.go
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

// PreferenceRepositoryInterface defines preference data access
type PreferenceRepositoryInterface interface {
	GetByUserID(ctx context.Context, userID uuid.UUID) (*entities.UserNotificationPreference, error)
	Upsert(ctx context.Context, prefs *entities.UserNotificationPreference) error
	IsServiceMuted(ctx context.Context, userID uuid.UUID, service string) (bool, error)
	IsNotificationTypeMuted(ctx context.Context, userID uuid.UUID, notifType string) (bool, error)
	UpdateLastDigestSentAt(ctx context.Context, userID uuid.UUID) error
}

// PreferenceHandler handles user preference HTTP requests
type PreferenceHandler struct {
	repo PreferenceRepositoryInterface
}

// NewPreferenceHandler creates a new preference handler
func NewPreferenceHandler(repo PreferenceRepositoryInterface) *PreferenceHandler {
	return &PreferenceHandler{repo: repo}
}

// getUserID extracts the verified user identity from Gin context safely
func (h *PreferenceHandler) getUserID(c *gin.Context) (uuid.UUID, bool) {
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
func (h *PreferenceHandler) convertToDTO(prefs *entities.UserNotificationPreference) *dto.PreferenceResponseDTO {
	return &dto.PreferenceResponseDTO{
		ID:                     prefs.ID,
		UserID:                 prefs.UserID,
		UserType:               prefs.UserType,
		InAppEnabled:           prefs.InAppEnabled,
		EmailEnabled:           prefs.EmailEnabled,
		PushEnabled:            prefs.PushEnabled,
		SMSEnabled:             prefs.SMSEnabled,
		WebhookEnabled:         prefs.WebhookEnabled,
		EmailAddress:           prefs.EmailAddress,
		PhoneNumber:            prefs.PhoneNumber,
		WebhookURL:             prefs.WebhookURL,
		MutedServices:          prefs.MutedServices,
		MutedNotificationTypes: prefs.MutedNotificationTypes,
		MutedPriorities:        prefs.MutedPriorities,
		QuietHoursEnabled:      prefs.QuietHoursEnabled,
		QuietHoursStart:        prefs.QuietHoursStart,
		QuietHoursEnd:          prefs.QuietHoursEnd,
		QuietHoursTimezone:     prefs.QuietHoursTimezone,
		DigestEnabled:          prefs.DigestEnabled,
		DigestFrequency:        prefs.DigestFrequency,
		DigestTime:             prefs.DigestTime,
		AutoDeleteEnabled:      prefs.AutoDeleteEnabled,
		AutoDeleteDays:         prefs.AutoDeleteDays,
		AutoDeleteReadOnly:     prefs.AutoDeleteReadOnly,
		AutoArchiveReadDays:    prefs.AutoArchiveReadDays,
		DefaultPageSize:        prefs.DefaultPageSize,
		SortOrder:              prefs.SortOrder,
		GroupByService:         prefs.GroupByService,
	}
}

// ============================================================================
// 1. GET /api/v1/preferences - Get user preferences
// ============================================================================
// @Summary Get notification preferences
// @Tags Preferences
// @Security BearerAuth
// @Success 200 {object} dto.PreferenceResponseDTO
// @Router /api/v1/preferences [get]
func (h *PreferenceHandler) GetPreferences(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	prefs, err := h.repo.GetByUserID(c.Request.Context(), userID)
	if err != nil {
		logger.Error("Failed to get preferences", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve preferences",
		})
		return
	}

	c.JSON(http.StatusOK, h.convertToDTO(prefs))
}

// ============================================================================
// 2. PUT /api/v1/preferences - Update all preferences
// ============================================================================
// @Summary Update notification preferences
// @Tags Preferences
// @Security BearerAuth
// @Param body body dto.UpdatePreferenceRequest true "Preference updates"
// @Success 200 {object} dto.PreferenceResponseDTO
// @Router /api/v1/preferences [put]
func (h *PreferenceHandler) UpdatePreferences(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	var req dto.UpdatePreferenceRequest
	if !validators.BindAndValidate(c, &req) {
		return
	}

	// Get existing preferences or create defaults
	currentPrefs, err := h.repo.GetByUserID(c.Request.Context(), userID)
	if err != nil {
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve preferences",
		})
		return
	}

	// Apply updates (only non-nil fields)
	if req.InAppEnabled != nil {
		currentPrefs.InAppEnabled = *req.InAppEnabled
	}
	if req.EmailEnabled != nil {
		currentPrefs.EmailEnabled = *req.EmailEnabled
	}
	if req.PushEnabled != nil {
		currentPrefs.PushEnabled = *req.PushEnabled
	}
	if req.SMSEnabled != nil {
		currentPrefs.SMSEnabled = *req.SMSEnabled
	}
	if req.WebhookEnabled != nil {
		currentPrefs.WebhookEnabled = *req.WebhookEnabled
	}
	if req.EmailAddress != nil {
		currentPrefs.EmailAddress = req.EmailAddress
	}
	if req.PhoneNumber != nil {
		currentPrefs.PhoneNumber = req.PhoneNumber
	}
	if req.WebhookURL != nil {
		currentPrefs.WebhookURL = req.WebhookURL
	}
	if req.MutedServices != nil {
		currentPrefs.MutedServices = req.MutedServices
	}
	if req.MutedTypes != nil {
		currentPrefs.MutedNotificationTypes = req.MutedTypes
	}
	if req.MutedPriorities != nil {
		currentPrefs.MutedPriorities = req.MutedPriorities
	}
	if req.QuietHoursEnabled != nil {
		currentPrefs.QuietHoursEnabled = *req.QuietHoursEnabled
	}
	if req.QuietHoursStart != nil {
		currentPrefs.QuietHoursStart = req.QuietHoursStart
	}
	if req.QuietHoursEnd != nil {
		currentPrefs.QuietHoursEnd = req.QuietHoursEnd
	}
	if req.QuietHoursTimezone != nil {
		currentPrefs.QuietHoursTimezone = *req.QuietHoursTimezone
	}
	if req.DigestEnabled != nil {
		currentPrefs.DigestEnabled = *req.DigestEnabled
	}
	if req.DigestFrequency != nil {
		currentPrefs.DigestFrequency = *req.DigestFrequency
	}
	if req.DigestTime != nil {
		currentPrefs.DigestTime = *req.DigestTime
	}
	if req.AutoDeleteEnabled != nil {
		currentPrefs.AutoDeleteEnabled = *req.AutoDeleteEnabled
	}
	if req.AutoDeleteDays != nil {
		currentPrefs.AutoDeleteDays = *req.AutoDeleteDays
	}

	currentPrefs.UpdatedAt = timePtr(time.Now().UTC())
	currentPrefs.LastUpdatedBy = stringPtr(userID.String())

	if err := h.repo.Upsert(c.Request.Context(), currentPrefs); err != nil {
		logger.Error("Failed to update preferences", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to update preferences",
		})
		return
	}

	c.JSON(http.StatusOK, h.convertToDTO(currentPrefs))
}

// ============================================================================
// 3. PATCH /api/v1/preferences/mute/service - Mute a service
// ============================================================================
// @Summary Mute notifications from a service
// @Tags Preferences
// @Security BearerAuth
// @Param body body dto.MuteServiceRequest true "Service name"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/preferences/mute/service [patch]
func (h *PreferenceHandler) MuteService(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	var req dto.MuteServiceRequest
	if !validators.BindAndValidate(c, &req) {
		return
	}

	prefs, err := h.repo.GetByUserID(c.Request.Context(), userID)
	if err != nil {
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve preferences",
		})
		return
	}

	// Check if already muted
	for _, s := range prefs.MutedServices {
		if s == req.Service {
			c.JSON(http.StatusOK, gin.H{"message": "Service already muted", "service": req.Service})
			return
		}
	}

	prefs.MutedServices = append(prefs.MutedServices, req.Service)
	prefs.UpdatedAt = timePtr(time.Now().UTC())

	if err := h.repo.Upsert(c.Request.Context(), prefs); err != nil {
		logger.Error("Failed to mute service", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to mute service",
		})
		return
	}

	c.JSON(http.StatusOK, gin.H{"message": "Service muted", "service": req.Service})
}

// ============================================================================
// 4. PATCH /api/v1/preferences/unmute/service - Unmute a service
// ============================================================================
// @Summary Unmute notifications from a service
// @Tags Preferences
// @Security BearerAuth
// @Param body body dto.MuteServiceRequest true "Service name"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/preferences/unmute/service [patch]
func (h *PreferenceHandler) UnmuteService(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	var req dto.MuteServiceRequest
	if !validators.BindAndValidate(c, &req) {
		return
	}

	prefs, err := h.repo.GetByUserID(c.Request.Context(), userID)
	if err != nil {
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve preferences",
		})
		return
	}

	newMuted := make([]string, 0, len(prefs.MutedServices))
	for _, s := range prefs.MutedServices {
		if s != req.Service {
			newMuted = append(newMuted, s)
		}
	}
	prefs.MutedServices = newMuted
	prefs.UpdatedAt = timePtr(time.Now().UTC())

	if err := h.repo.Upsert(c.Request.Context(), prefs); err != nil {
		logger.Error("Failed to unmute service", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to unmute service",
		})
		return
	}

	c.JSON(http.StatusOK, gin.H{"message": "Service unmuted", "service": req.Service})
}

// ============================================================================
// 5. PATCH /api/v1/preferences/mute/type - Mute notification type
// ============================================================================
// @Summary Mute a notification type
// @Tags Preferences
// @Security BearerAuth
// @Param body body dto.MuteTypeRequest true "Notification type"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/preferences/mute/type [patch]
func (h *PreferenceHandler) MuteNotificationType(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	var req dto.MuteTypeRequest
	if !validators.BindAndValidate(c, &req) {
		return
	}

	prefs, err := h.repo.GetByUserID(c.Request.Context(), userID)
	if err != nil {
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve preferences",
		})
		return
	}

	for _, t := range prefs.MutedNotificationTypes {
		if t == req.NotificationType {
			c.JSON(http.StatusOK, gin.H{"message": "Type already muted", "type": req.NotificationType})
			return
		}
	}

	prefs.MutedNotificationTypes = append(prefs.MutedNotificationTypes, req.NotificationType)
	prefs.UpdatedAt = timePtr(time.Now().UTC())

	if err := h.repo.Upsert(c.Request.Context(), prefs); err != nil {
		logger.Error("Failed to mute notification type", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to mute notification type",
		})
		return
	}

	c.JSON(http.StatusOK, gin.H{"message": "Notification type muted", "type": req.NotificationType})
}

// ============================================================================
// 6. PATCH /api/v1/preferences/quiet-hours - Update quiet hours
// ============================================================================
// @Summary Configure quiet hours
// @Tags Preferences
// @Security BearerAuth
// @Param body body dto.QuietHoursRequest true "Quiet hours settings"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/preferences/quiet-hours [patch]
func (h *PreferenceHandler) UpdateQuietHours(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	var req dto.QuietHoursRequest
	if !validators.BindAndValidate(c, &req) {
		return
	}

	prefs, err := h.repo.GetByUserID(c.Request.Context(), userID)
	if err != nil {
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve preferences",
		})
		return
	}

	prefs.QuietHoursEnabled = req.Enabled
	if req.Start != nil {
		prefs.QuietHoursStart = req.Start
	}
	if req.End != nil {
		prefs.QuietHoursEnd = req.End
	}
	if req.Timezone != nil {
		prefs.QuietHoursTimezone = *req.Timezone
	}
	prefs.UpdatedAt = timePtr(time.Now().UTC())

	if err := h.repo.Upsert(c.Request.Context(), prefs); err != nil {
		logger.Error("Failed to update quiet hours", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to update quiet hours",
		})
		return
	}

	c.JSON(http.StatusOK, gin.H{
		"message":             "Quiet hours updated",
		"quiet_hours_enabled": prefs.QuietHoursEnabled,
		"quiet_hours_start":   prefs.QuietHoursStart,
		"quiet_hours_end":     prefs.QuietHoursEnd,
		"timezone":            prefs.QuietHoursTimezone,
	})
}

// ============================================================================
// 7. PATCH /api/v1/preferences/digest - Update digest settings
// ============================================================================
// @Summary Configure digest notifications
// @Tags Preferences
// @Security BearerAuth
// @Param body body dto.DigestRequest true "Digest settings"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/preferences/digest [patch]
func (h *PreferenceHandler) UpdateDigest(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	var req dto.DigestRequest
	if !validators.BindAndValidate(c, &req) {
		return
	}

	prefs, err := h.repo.GetByUserID(c.Request.Context(), userID)
	if err != nil {
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve preferences",
		})
		return
	}

	prefs.DigestEnabled = req.Enabled
	if req.Frequency != nil {
		prefs.DigestFrequency = *req.Frequency
	}
	if req.Time != nil {
		prefs.DigestTime = *req.Time
	}
	prefs.UpdatedAt = timePtr(time.Now().UTC())

	if err := h.repo.Upsert(c.Request.Context(), prefs); err != nil {
		logger.Error("Failed to update digest settings", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to update digest settings",
		})
		return
	}

	c.JSON(http.StatusOK, gin.H{
		"message":          "Digest settings updated",
		"digest_enabled":   prefs.DigestEnabled,
		"digest_frequency": prefs.DigestFrequency,
		"digest_time":      prefs.DigestTime,
	})
}

// Helper functions
func timePtr(t time.Time) *time.Time {
	return &t
}

func stringPtr(s string) *string {
	return &s
}
