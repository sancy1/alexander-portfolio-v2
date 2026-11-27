// File: internal/api/handlers/admin_handler.go
package handlers

import (
	"context"
	"net/http"
	"time"

	"github.com/gin-gonic/gin"
	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/dto"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// AnalyticsRepositoryInterface defines analytics data access
type AnalyticsRepositoryInterface interface {
	GetDailyAnalytics(ctx context.Context, startDate, endDate time.Time, sourceService, notificationType, userType *string) ([]entities.NotificationAnalyticsDaily, error)
	GetUserAnalytics(ctx context.Context, userID uuid.UUID, startDate, endDate time.Time) ([]entities.NotificationAnalyticsDaily, error)
}

// NotificationRepositoryForAdmin defines notification repo methods for admin
type NotificationRepositoryForAdmin interface {
	GetUnreadCount(ctx context.Context, userID uuid.UUID) (int64, error)
	GetByUserID(ctx context.Context, userID uuid.UUID, limit, offset int) ([]entities.Notification, int64, error)
}

// AdminHandler handles admin-only analytics endpoints
type AdminHandler struct {
	analyticsRepo AnalyticsRepositoryInterface
	notifyRepo    NotificationRepositoryForAdmin
}

// NewAdminHandler creates a new admin handler
func NewAdminHandler(
	analyticsRepo AnalyticsRepositoryInterface,
	notifyRepo NotificationRepositoryForAdmin,
) *AdminHandler {
	return &AdminHandler{
		analyticsRepo: analyticsRepo,
		notifyRepo:    notifyRepo,
	}
}

// isAdmin checks if the authenticated user has admin role
func (h *AdminHandler) isAdmin(c *gin.Context) bool {
	userType := c.GetString("userType")
	return userType == "admin" || userType == "system"
}

// mapNotificationToDTO formats raw notification entity collections for client responses cleanly
func (h *AdminHandler) mapNotificationToDTO(n *entities.Notification) gin.H {
	var readAtStr string
	if n.ReadAt != nil {
		readAtStr = n.ReadAt.Format(time.RFC3339)
	}

	messageContent := ""
	if n.ShortMessage != nil {
		messageContent = *n.ShortMessage
	}

	return gin.H{
		"id":                n.ID.String(),
		"user_id":           n.UserID.String(),
		"user_type":         n.UserType,
		"source_service":    n.SourceService,
		"notification_type": n.NotificationType,
		"priority":          n.Priority,
		"title":             n.Title,
		"message":           messageContent,
		"is_read":           n.IsRead,
		"read_at":           readAtStr,
		"created_at":        n.CreatedAt.Format(time.RFC3339),
	}
}

// ============================================================================
// 1. GET /api/v1/admin/analytics/daily - Get daily aggregated metrics
// ============================================================================
// @Summary Get daily notification analytics
// @Tags Admin Analytics
// @Security BearerAuth
// @Param start_date query string false "Start date YYYY-MM-DD"
// @Param end_date query string false "End date YYYY-MM-DD"
// @Success 200 {object} map[string]interface{}
// @Failure 403 {object} map[string]interface{}
// @Router /api/v1/admin/analytics/daily [get]
func (h *AdminHandler) GetDailyAnalytics(c *gin.Context) {
	if !h.isAdmin(c) {
		c.JSON(http.StatusForbidden, gin.H{
			"error":   "forbidden",
			"message": "Admin access required",
		})
		return
	}

	startDateStr := c.DefaultQuery("start_date", time.Now().AddDate(0, -7, 0).Format("2006-01-02"))
	endDateStr := c.DefaultQuery("end_date", time.Now().Format("2006-01-02"))

	startDate, err := time.Parse("2006-01-02", startDateStr)
	if err != nil {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "invalid_date",
			"message": "Invalid start_date format. Use YYYY-MM-DD",
		})
		return
	}

	endDate, err := time.Parse("2006-01-02", endDateStr)
	if err != nil {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "invalid_date",
			"message": "Invalid end_date format. Use YYYY-MM-DD",
		})
		return
	}

	var sourceService, notificationType, userType *string
	if ss := c.Query("source_service"); ss != "" {
		sourceService = &ss
	}
	if nt := c.Query("notification_type"); nt != "" {
		notificationType = &nt
	}
	if ut := c.Query("user_type"); ut != "" {
		userType = &ut
	}

	analytics, err := h.analyticsRepo.GetDailyAnalytics(
		c.Request.Context(),
		startDate, endDate,
		sourceService, notificationType, userType,
	)
	if err != nil {
		logger.Error("Failed to get daily analytics", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve analytics",
		})
		return
	}

	items := make([]dto.AnalyticsResponseDTO, len(analytics))
	for i, a := range analytics {
		var readRate, ctr *float64
		if a.ReadRate != nil {
			readRate = a.ReadRate
		}
		if a.ClickThroughRate != nil {
			ctr = a.ClickThroughRate
		}
		items[i] = dto.AnalyticsResponseDTO{
			Date:               a.AnalyticsDate.Format("2006-01-02"),
			SourceService:      a.SourceService,
			NotificationType:   a.NotificationType,
			UserType:           a.UserType,
			TotalSent:          a.TotalSent,
			TotalDelivered:     a.TotalDelivered,
			TotalRead:          a.TotalRead,
			TotalClicked:       a.TotalClicked,
			TotalDismissed:     a.TotalDismissed,
			TotalArchived:      a.TotalArchived,
			TotalDeleted:       a.TotalDeleted,
			UniqueUsersReached: a.UniqueUsersReached,
			UniqueUsersRead:    a.UniqueUsersRead,
			ReadRate:           readRate,
			ClickThroughRate:   ctr,
		}
	}

	c.JSON(http.StatusOK, gin.H{
		"analytics": items,
		"period": gin.H{
			"start_date": startDateStr,
			"end_date":   endDateStr,
		},
	})
}

// ============================================================================
// 2. GET /api/v1/admin/analytics/user/:user_id - Get analytics for specific user
// ============================================================================
// @Summary Get notification analytics for a user
// @Tags Admin Analytics
// @Security BearerAuth
// @Param user_id path string true "User UUID"
// @Param start_date query string false "Start date YYYY-MM-DD"
// @Param end_date query string false "End date YYYY-MM-DD"
// @Success 200 {object} map[string]interface{}
// @Failure 403 {object} map[string]interface{}
// @Router /api/v1/admin/analytics/user/{user_id} [get]
func (h *AdminHandler) GetUserAnalytics(c *gin.Context) {
	if !h.isAdmin(c) {
		c.JSON(http.StatusForbidden, gin.H{
			"error":   "forbidden",
			"message": "Admin access required",
		})
		return
	}

	targetUserID, err := uuid.Parse(c.Param("user_id"))
	if err != nil {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "invalid_user_id",
			"message": "Invalid user ID format",
		})
		return
	}

	startDate, endDate, ok := parseAnalyticsDateRange(c, 30)
	if !ok {
		return
	}

	analytics, err := h.analyticsRepo.GetUserAnalytics(c.Request.Context(), targetUserID, startDate, endDate)
	if err != nil {
		logger.Error("Failed to get user analytics", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve user analytics",
		})
		return
	}

	unreadCount, err := h.notifyRepo.GetUnreadCount(c.Request.Context(), targetUserID)
	if err != nil {
		logger.Error("Failed to get user unread count", zap.Error(err))
		unreadCount = 0
	}

	notifications, total, err := h.notifyRepo.GetByUserID(c.Request.Context(), targetUserID, 10, 0)
	if err != nil {
		logger.Error("Failed to get user notifications", zap.Error(err))
		notifications = []entities.Notification{}
		total = 0
	}

	var readRate float64
	if total > 0 {
		readCount := 0
		for _, n := range notifications {
			if n.IsRead {
				readCount++
			}
		}
		readRate = (float64(readCount) / float64(len(notifications))) * 100
	}

	recentDTOs := make([]gin.H, len(notifications))
	for i, n := range notifications {
		recentDTOs[i] = h.mapNotificationToDTO(&n)
	}

	c.JSON(http.StatusOK, gin.H{
		"user_id":             targetUserID.String(),
		"analytics":           analytics,
		"period":              gin.H{"start_date": startDate.Format("2006-01-02"), "end_date": endDate.Format("2006-01-02")},
		"unread_count":        unreadCount,
		"total_notifications": total,
		"read_rate":           readRate,
		"recent":              recentDTOs,
	})
}

func parseAnalyticsDateRange(c *gin.Context, defaultDays int) (time.Time, time.Time, bool) {
	startDateStr := c.Query("start_date")
	endDateStr := c.Query("end_date")
	now := time.Now().UTC()
	if startDateStr == "" {
		startDateStr = now.AddDate(0, 0, -defaultDays).Format("2006-01-02")
	}
	if endDateStr == "" {
		endDateStr = now.Format("2006-01-02")
	}

	startDate, err := time.Parse("2006-01-02", startDateStr)
	if err != nil {
		c.JSON(http.StatusBadRequest, gin.H{"error": "invalid_date", "message": "Invalid start_date format. Use YYYY-MM-DD"})
		return time.Time{}, time.Time{}, false
	}
	endDate, err := time.Parse("2006-01-02", endDateStr)
	if err != nil {
		c.JSON(http.StatusBadRequest, gin.H{"error": "invalid_date", "message": "Invalid end_date format. Use YYYY-MM-DD"})
		return time.Time{}, time.Time{}, false
	}
	if startDate.After(endDate) {
		c.JSON(http.StatusBadRequest, gin.H{"error": "invalid_date_range", "message": "start_date must be on or before end_date"})
		return time.Time{}, time.Time{}, false
	}
	return startDate, endDate, true
}

// ============================================================================
// 3. GET /api/v1/admin/analytics/notification-types - Get breakdown by type
// ============================================================================
// @Summary Get notification type analytics
// @Tags Admin Analytics
// @Security BearerAuth
// @Success 200 {object} map[string]interface{}
// @Failure 403 {object} map[string]interface{}
// @Router /api/v1/admin/analytics/notification-types [get]
func (h *AdminHandler) GetNotificationTypeBreakdown(c *gin.Context) {
	if !h.isAdmin(c) {
		c.JSON(http.StatusForbidden, gin.H{
			"error":   "forbidden",
			"message": "Admin access required",
		})
		return
	}

	startDateStr := c.DefaultQuery("start_date", time.Now().AddDate(0, -30, 0).Format("2006-01-02"))
	endDateStr := c.DefaultQuery("end_date", time.Now().Format("2006-01-02"))

	startDate, err := time.Parse("2006-01-02", startDateStr)
	if err != nil {
		c.JSON(http.StatusBadRequest, gin.H{"error": "invalid_date", "message": "Invalid start_date"})
		return
	}

	endDate, err := time.Parse("2006-01-02", endDateStr)
	if err != nil {
		c.JSON(http.StatusBadRequest, gin.H{"error": "invalid_date", "message": "Invalid end_date"})
		return
	}

	analytics, err := h.analyticsRepo.GetDailyAnalytics(
		c.Request.Context(),
		startDate, endDate,
		nil, nil, nil,
	)
	if err != nil {
		logger.Error("Failed to get analytics", zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve analytics",
		})
		return
	}

	typeBreakdown := make(map[string]int)
	serviceBreakdown := make(map[string]int)

	for _, a := range analytics {
		if a.NotificationType != nil {
			typeBreakdown[*a.NotificationType] += a.TotalSent
		}
		if a.SourceService != nil {
			serviceBreakdown[*a.SourceService] += a.TotalSent
		}
	}

	c.JSON(http.StatusOK, gin.H{
		"by_notification_type": typeBreakdown,
		"by_source_service":    serviceBreakdown,
		"period": gin.H{
			"start_date": startDateStr,
			"end_date":   endDateStr,
		},
	})
}
