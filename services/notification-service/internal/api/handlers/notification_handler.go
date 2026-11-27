// File: internal/api/handlers/notification_handler.go
package handlers

import (
	"context"
	"net/http"

	"github.com/gin-gonic/gin"
	"github.com/google/uuid"

	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/api/validators"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/dto"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

type NotificationRepositoryInterface interface {
	GetByUserID(ctx context.Context, userID uuid.UUID, limit, offset int) ([]entities.Notification, int64, error)
	GetByID(ctx context.Context, id, userID uuid.UUID) (*entities.Notification, error)
	GetUnreadCount(ctx context.Context, userID uuid.UUID) (int64, error)
	MarkAsRead(ctx context.Context, id, userID uuid.UUID) error
	MarkAsUnread(ctx context.Context, id, userID uuid.UUID) error
	Archive(ctx context.Context, id, userID uuid.UUID) error
	RestoreFromArchive(ctx context.Context, id, userID uuid.UUID) error
	SoftDelete(ctx context.Context, id, userID uuid.UUID) error
	Dismiss(ctx context.Context, id, userID uuid.UUID) error
	Flag(ctx context.Context, id, userID uuid.UUID) error
	Pin(ctx context.Context, id, userID uuid.UUID) error
	BulkMarkAsRead(ctx context.Context, ids []uuid.UUID, userID uuid.UUID) error
	BulkSoftDelete(ctx context.Context, ids []uuid.UUID, userID uuid.UUID) error
}

type NotificationCacheInterface interface {
	GetUnreadCount(ctx context.Context, userID uuid.UUID) (int64, error)
	IncrementUnreadCount(ctx context.Context, userID uuid.UUID) error
	DecrementUnreadCount(ctx context.Context, userID uuid.UUID) error
	AddToInbox(ctx context.Context, n *entities.Notification) error
	RemoveFromInbox(ctx context.Context, userID uuid.UUID, notificationID uuid.UUID) error
	MarkAsReadInCache(ctx context.Context, userID uuid.UUID, notificationID uuid.UUID) error
	// Extended interface features to clear bulk cache drift variants
	BulkRemoveFromInbox(ctx context.Context, userID uuid.UUID, notificationIDs []uuid.UUID) error
	BulkMarkAsReadInCache(ctx context.Context, userID uuid.UUID, notificationIDs []uuid.UUID) error
}

type WebSocketBroadcasterForHandler interface {
	BroadcastToUser(userID string, message interface{})
	SendUnreadCountUpdate(userID string, count int64)
}

type NotificationHandler struct {
	repo      NotificationRepositoryInterface
	cache     NotificationCacheInterface
	websocket WebSocketBroadcasterForHandler
}

func NewNotificationHandler(
	repo NotificationRepositoryInterface,
	cache NotificationCacheInterface,
	websocket WebSocketBroadcasterForHandler,
) *NotificationHandler {
	return &NotificationHandler{
		repo:      repo,
		cache:     cache,
		websocket: websocket,
	}
}

func (h *NotificationHandler) getUserID(c *gin.Context) (uuid.UUID, bool) {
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

func (h *NotificationHandler) convertToDTO(n *entities.Notification) *dto.NotificationResponseDTO {
	shortMsgVal := ""
	if n.ShortMessage != nil {
		shortMsgVal = *n.ShortMessage
	}

	return &dto.NotificationResponseDTO{
		ID:               n.ID,
		UserID:           n.UserID,
		UserType:         n.UserType,
		SourceService:    n.SourceService,
		EventType:        n.EventType,
		NotificationType: n.NotificationType,
		Title:            n.Title,
		Message:          n.Message,
		ShortMessage:     shortMsgVal,
		Priority:         n.Priority,
		IsCritical:       n.IsCritical,
		Metadata:         n.Metadata,
		Actions:          n.Actions,
		IsRead:           n.IsRead,
		IsArchived:       n.IsArchived,
		IsDeleted:        n.IsDeleted,
		IsDismissed:      n.IsDismissed,
		IsFlagged:        n.IsFlagged,
		IsPinned:         n.IsPinned,
		CreatedAt:        n.CreatedAt,
		ReadAt:           n.ReadAt,
		DeliveredAt:      n.DeliveredAt,
		SeenAt:           n.SeenAt,
		ExpiresAt:        n.ExpiresAt,
	}
}

func (h *NotificationHandler) broadcastUnreadCount(ctx context.Context, userID uuid.UUID) {
	count, err := h.cache.GetUnreadCount(ctx, userID)
	if err != nil {
		count, _ = h.repo.GetUnreadCount(ctx, userID)
	}
	if h.websocket != nil {
		h.websocket.SendUnreadCountUpdate(userID.String(), count)
	}
}

// GetNotifications godoc
// @Summary List the current user's notifications
// @Tags Notifications
// @Security BearerAuth
// @Param page query int false "Page number"
// @Param pageSize query int false "Page size (1-100)"
// @Success 200 {object} dto.PaginatedResponse
// @Failure 401 {object} map[string]interface{}
// @Router /api/v1/notifications [get]
func (h *NotificationHandler) GetNotifications(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	var req dto.GetNotificationsRequest
	if !validators.BindQueryAndValidate(c, &req) {
		return
	}

	offset := (req.Page - 1) * req.PageSize

	notifications, total, err := h.repo.GetByUserID(c.Request.Context(), userID, req.PageSize, offset)
	if err != nil {
		logger.Error("Failed to get notifications", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve notifications",
		})
		return
	}

	items := make([]dto.NotificationResponseDTO, len(notifications))
	for i, n := range notifications {
		items[i] = *h.convertToDTO(&n)
	}

	totalPages := int(total) / req.PageSize
	if int(total)%req.PageSize > 0 {
		totalPages++
	}

	c.JSON(http.StatusOK, dto.PaginatedResponse{
		Data:       items,
		Total:      total,
		Page:       req.Page,
		PageSize:   req.PageSize,
		TotalPages: totalPages,
	})
}

// GetUnreadCount godoc
// @Summary Get the current user's unread count
// @Tags Notifications
// @Security BearerAuth
// @Success 200 {object} dto.UnreadCountResponse
// @Router /api/v1/notifications/unread-count [get]
func (h *NotificationHandler) GetUnreadCount(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	count, err := h.cache.GetUnreadCount(c.Request.Context(), userID)
	if err != nil {
		count, err = h.repo.GetUnreadCount(c.Request.Context(), userID)
		if err != nil {
			logger.Error("Failed to get unread count", zap.Error(err))
			c.JSON(http.StatusInternalServerError, gin.H{
				"error":   "internal_error",
				"message": "Failed to retrieve unread count",
			})
			return
		}
	}

	c.JSON(http.StatusOK, dto.UnreadCountResponse{UnreadCount: count})
}

// GetNotification godoc
// @Summary Get one notification
// @Tags Notifications
// @Security BearerAuth
// @Param id path string true "Notification UUID"
// @Success 200 {object} dto.NotificationResponseDTO
// @Failure 404 {object} map[string]interface{}
// @Router /api/v1/notifications/{id} [get]
func (h *NotificationHandler) GetNotification(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	var uriReq dto.MarkReadRequest
	if !validators.BindURIAndValidate(c, &uriReq) {
		return
	}

	notification, err := h.repo.GetByID(c.Request.Context(), uriReq.NotificationID, userID)
	if err != nil {
		c.JSON(http.StatusNotFound, gin.H{
			"error":   "not_found",
			"message": "Notification not found",
		})
		return
	}

	c.JSON(http.StatusOK, h.convertToDTO(notification))
}

// MarkAsRead godoc
// @Summary Mark a notification as read
// @Tags Notifications
// @Security BearerAuth
// @Param id path string true "Notification UUID"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/notifications/{id}/read [patch]
func (h *NotificationHandler) MarkAsRead(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	var uriReq dto.MarkReadRequest
	if !validators.BindURIAndValidate(c, &uriReq) {
		return
	}

	if err := h.repo.MarkAsRead(c.Request.Context(), uriReq.NotificationID, userID); err != nil {
		c.JSON(http.StatusNotFound, gin.H{
			"error":   "not_found",
			"message": "Notification not found",
		})
		return
	}

	if err := h.cache.MarkAsReadInCache(c.Request.Context(), userID, uriReq.NotificationID); err != nil {
		logger.Warn("Failed to update cache structure state", zap.Error(err))
	}

	h.broadcastUnreadCount(c.Request.Context(), userID)

	if h.websocket != nil {
		h.websocket.BroadcastToUser(userID.String(), map[string]interface{}{
			"type":            "notification_updated",
			"notification_id": uriReq.NotificationID.String(),
			"action":          "read",
			"is_read":         true,
		})
	}

	c.JSON(http.StatusOK, gin.H{"message": "Notification marked as read"})
}

// MarkAsUnread godoc
// @Summary Mark a notification as unread
// @Tags Notifications
// @Security BearerAuth
// @Param id path string true "Notification UUID"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/notifications/{id}/unread [patch]
func (h *NotificationHandler) MarkAsUnread(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	notificationID, valid := validators.ValidateUUID(c, c.Param("id"), "notification ID")
	if !valid {
		return
	}

	if err := h.repo.MarkAsUnread(c.Request.Context(), notificationID, userID); err != nil {
		c.JSON(http.StatusNotFound, gin.H{
			"error":   "not_found",
			"message": "Notification not found",
		})
		return
	}

	// Fetch full model entity to sync the cache representation safely
	if currentNotif, err := h.repo.GetByID(c.Request.Context(), notificationID, userID); err == nil {
		_ = h.cache.AddToInbox(c.Request.Context(), currentNotif)
	}

	h.broadcastUnreadCount(c.Request.Context(), userID)

	if h.websocket != nil {
		h.websocket.BroadcastToUser(userID.String(), map[string]interface{}{
			"type":            "notification_updated",
			"notification_id": notificationID.String(),
			"action":          "unread",
			"is_read":         false,
		})
	}

	c.JSON(http.StatusOK, gin.H{"message": "Notification marked as unread"})
}

// Archive godoc
// @Summary Archive a notification
// @Tags Notifications
// @Security BearerAuth
// @Param id path string true "Notification UUID"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/notifications/{id}/archive [patch]
func (h *NotificationHandler) Archive(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	notificationID, valid := validators.ValidateUUID(c, c.Param("id"), "notification ID")
	if !valid {
		return
	}

	if err := h.repo.Archive(c.Request.Context(), notificationID, userID); err != nil {
		c.JSON(http.StatusNotFound, gin.H{
			"error":   "not_found",
			"message": "Notification not found",
		})
		return
	}

	if err := h.cache.RemoveFromInbox(c.Request.Context(), userID, notificationID); err != nil {
		logger.Warn("Failed to remove from cache inbox pool", zap.Error(err))
	}

	h.broadcastUnreadCount(c.Request.Context(), userID)

	if h.websocket != nil {
		h.websocket.BroadcastToUser(userID.String(), map[string]interface{}{
			"type":            "notification_updated",
			"notification_id": notificationID.String(),
			"action":          "archived",
			"is_archived":     true,
		})
	}

	c.JSON(http.StatusOK, gin.H{"message": "Notification archived"})
}

// RestoreFromArchive godoc
// @Summary Restore an archived notification
// @Tags Notifications
// @Security BearerAuth
// @Param id path string true "Notification UUID"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/notifications/{id}/restore [patch]
func (h *NotificationHandler) RestoreFromArchive(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	notificationID, valid := validators.ValidateUUID(c, c.Param("id"), "notification ID")
	if !valid {
		return
	}

	if err := h.repo.RestoreFromArchive(c.Request.Context(), notificationID, userID); err != nil {
		c.JSON(http.StatusNotFound, gin.H{
			"error":   "not_found",
			"message": "Notification not found",
		})
		return
	}

	if currentNotif, err := h.repo.GetByID(c.Request.Context(), notificationID, userID); err == nil {
		_ = h.cache.AddToInbox(c.Request.Context(), currentNotif)
	}

	h.broadcastUnreadCount(c.Request.Context(), userID)

	if h.websocket != nil {
		h.websocket.BroadcastToUser(userID.String(), map[string]interface{}{
			"type":            "notification_updated",
			"notification_id": notificationID.String(),
			"action":          "restored",
			"is_archived":     false,
		})
	}

	c.JSON(http.StatusOK, gin.H{"message": "Notification restored from archive"})
}

// Delete godoc
// @Summary Delete a notification
// @Tags Notifications
// @Security BearerAuth
// @Param id path string true "Notification UUID"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/notifications/{id} [delete]
func (h *NotificationHandler) Delete(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	notificationID, valid := validators.ValidateUUID(c, c.Param("id"), "notification ID")
	if !valid {
		return
	}

	if err := h.repo.SoftDelete(c.Request.Context(), notificationID, userID); err != nil {
		c.JSON(http.StatusNotFound, gin.H{
			"error":   "not_found",
			"message": "Notification not found",
		})
		return
	}

	if err := h.cache.RemoveFromInbox(c.Request.Context(), userID, notificationID); err != nil {
		logger.Warn("Failed to remove from cache", zap.Error(err))
	}

	h.broadcastUnreadCount(c.Request.Context(), userID)

	if h.websocket != nil {
		h.websocket.BroadcastToUser(userID.String(), map[string]interface{}{
			"type":            "notification_deleted",
			"notification_id": notificationID.String(),
			"action":          "deleted",
		})
	}

	c.JSON(http.StatusOK, gin.H{"message": "Notification deleted"})
}

// Dismiss godoc
// @Summary Dismiss a notification
// @Tags Notifications
// @Security BearerAuth
// @Param id path string true "Notification UUID"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/notifications/{id}/dismiss [post]
func (h *NotificationHandler) Dismiss(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	notificationID, valid := validators.ValidateUUID(c, c.Param("id"), "notification ID")
	if !valid {
		return
	}

	if err := h.repo.Dismiss(c.Request.Context(), notificationID, userID); err != nil {
		c.JSON(http.StatusNotFound, gin.H{
			"error":   "not_found",
			"message": "Notification not found",
		})
		return
	}

	if err := h.cache.RemoveFromInbox(c.Request.Context(), userID, notificationID); err != nil {
		logger.Warn("Failed to remove from cache", zap.Error(err))
	}

	h.broadcastUnreadCount(c.Request.Context(), userID)

	if h.websocket != nil {
		h.websocket.BroadcastToUser(userID.String(), map[string]interface{}{
			"type":            "notification_updated",
			"notification_id": notificationID.String(),
			"action":          "dismissed",
			"is_dismissed":    true,
		})
	}

	c.JSON(http.StatusOK, gin.H{"message": "Notification dismissed"})
}

// Flag godoc
// @Summary Flag a notification
// @Tags Notifications
// @Security BearerAuth
// @Param id path string true "Notification UUID"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/notifications/{id}/flag [post]
func (h *NotificationHandler) Flag(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	notificationID, valid := validators.ValidateUUID(c, c.Param("id"), "notification ID")
	if !valid {
		return
	}

	if err := h.repo.Flag(c.Request.Context(), notificationID, userID); err != nil {
		c.JSON(http.StatusNotFound, gin.H{
			"error":   "not_found",
			"message": "Notification not found",
		})
		return
	}

	if h.websocket != nil {
		h.websocket.BroadcastToUser(userID.String(), map[string]interface{}{
			"type":            "notification_updated",
			"notification_id": notificationID.String(),
			"action":          "flagged",
			"is_flagged":      true,
		})
	}

	c.JSON(http.StatusOK, gin.H{"message": "Notification flagged for follow-up"})
}

// Pin godoc
// @Summary Pin a notification
// @Tags Notifications
// @Security BearerAuth
// @Param id path string true "Notification UUID"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/notifications/{id}/pin [post]
func (h *NotificationHandler) Pin(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	notificationID, valid := validators.ValidateUUID(c, c.Param("id"), "notification ID")
	if !valid {
		return
	}

	if err := h.repo.Pin(c.Request.Context(), notificationID, userID); err != nil {
		c.JSON(http.StatusNotFound, gin.H{
			"error":   "not_found",
			"message": "Notification not found",
		})
		return
	}

	if h.websocket != nil {
		h.websocket.BroadcastToUser(userID.String(), map[string]interface{}{
			"type":            "notification_updated",
			"notification_id": notificationID.String(),
			"action":          "pinned",
			"is_pinned":       true,
		})
	}

	c.JSON(http.StatusOK, gin.H{"message": "Notification pinned to top"})
}

// BulkMarkAsRead godoc
// @Summary Mark multiple notifications as read
// @Tags Notifications
// @Security BearerAuth
// @Param body body dto.BulkOperationRequest true "Notification IDs"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/notifications/bulk-read [post]
func (h *NotificationHandler) BulkMarkAsRead(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	var req dto.BulkOperationRequest
	if !validators.BindAndValidate(c, &req) {
		return
	}

	if len(req.IDs) == 0 {
		c.JSON(http.StatusBadRequest, gin.H{"error": "bad_request", "message": "No identifiers provided for bulk execution"})
		return
	}

	if err := h.repo.BulkMarkAsRead(c.Request.Context(), req.IDs, userID); err != nil {
		logger.Error("Failed to bulk mark as read", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to bulk mark notifications as read",
		})
		return
	}

	// Fix structural leak: update cached elements inside the Redis pipeline
	if err := h.cache.BulkMarkAsReadInCache(c.Request.Context(), userID, req.IDs); err != nil {
		logger.Warn("Bulk cache operation execution failed", zap.Error(err))
	}

	h.broadcastUnreadCount(c.Request.Context(), userID)

	if h.websocket != nil {
		idStrings := make([]string, len(req.IDs))
		for i, id := range req.IDs {
			idStrings[i] = id.String()
		}
		h.websocket.BroadcastToUser(userID.String(), map[string]interface{}{
			"type":             "bulk_notification_updated",
			"notification_ids": idStrings,
			"action":           "read",
			"is_read":          true,
		})
	}

	c.JSON(http.StatusOK, gin.H{"message": "Notifications marked as read"})
}

// BulkSoftDelete godoc
// @Summary Delete multiple notifications
// @Tags Notifications
// @Security BearerAuth
// @Param body body dto.BulkOperationRequest true "Notification IDs"
// @Success 200 {object} map[string]interface{}
// @Router /api/v1/notifications/bulk-delete [delete]
func (h *NotificationHandler) BulkSoftDelete(c *gin.Context) {
	userID, ok := h.getUserID(c)
	if !ok {
		return
	}

	var req dto.BulkOperationRequest
	if !validators.BindAndValidate(c, &req) {
		return
	}

	if len(req.IDs) == 0 {
		c.JSON(http.StatusBadRequest, gin.H{"error": "bad_request", "message": "No identifiers provided for bulk execution"})
		return
	}

	if err := h.repo.BulkSoftDelete(c.Request.Context(), req.IDs, userID); err != nil {
		logger.Error("Failed to bulk soft delete", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to bulk delete notifications",
		})
		return
	}

	// Fix structural leak: clear deleted elements out of real-time Redis structures
	if err := h.cache.BulkRemoveFromInbox(c.Request.Context(), userID, req.IDs); err != nil {
		logger.Warn("Bulk cache deletion failed", zap.Error(err))
	}

	h.broadcastUnreadCount(c.Request.Context(), userID)

	if h.websocket != nil {
		idStrings := make([]string, len(req.IDs))
		for i, id := range req.IDs {
			idStrings[i] = id.String()
		}
		h.websocket.BroadcastToUser(userID.String(), map[string]interface{}{
			"type":             "bulk_notification_deleted",
			"notification_ids": idStrings,
			"action":           "deleted",
		})
	}

	c.JSON(http.StatusOK, gin.H{"message": "Notifications deleted"})
}
