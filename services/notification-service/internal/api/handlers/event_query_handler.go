// File: internal/api/handlers/event_query_handler.go
// Purpose: HTTP handlers for querying the central event store
// Layer: API Handlers

package handlers

import (
	"encoding/json"
	"net/http"
	"strconv"

	"github.com/gin-gonic/gin"
	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/repositories"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// EventQueryHandler handles event query API endpoints
type EventQueryHandler struct {
	eventRepo *repositories.EventRepository
}

// NewEventQueryHandler creates a new event query handler
func NewEventQueryHandler(eventRepo *repositories.EventRepository) *EventQueryHandler {
	return &EventQueryHandler{
		eventRepo: eventRepo,
	}
}

// EventResponseDTO represents an event in API responses
type EventResponseDTO struct {
	ID            string                 `json:"id"`
	EventID       string                 `json:"eventId"`
	EventType     string                 `json:"eventType"`
	SourceService string                 `json:"sourceService"`
	UserID        *string                `json:"userId,omitempty"`
	UserType      *string                `json:"userType,omitempty"`
	Payload       map[string]interface{} `json:"payload"`
	Metadata      map[string]interface{} `json:"metadata,omitempty"`
	ProcessedAt   *string                `json:"processedAt,omitempty"`
	CreatedAt     string                 `json:"createdAt"`
}

// PaginatedEventResponse represents a paginated list of events
type PaginatedEventResponse struct {
	Data       []EventResponseDTO `json:"data"`
	Total      int64              `json:"total"`
	Page       int                `json:"page"`
	PageSize   int                `json:"pageSize"`
	TotalPages int                `json:"totalPages"`
}

// convertToDTO converts an Event entity to a response DTO
func (h *EventQueryHandler) convertToDTO(e *entities.Event) EventResponseDTO {
	dto := EventResponseDTO{
		ID:            e.ID.String(),
		EventID:       e.EventID.String(),
		EventType:     e.EventType,
		SourceService: e.SourceService,
		Payload:       make(map[string]interface{}),
		Metadata:      e.Metadata,
		CreatedAt:     e.CreatedAt.Format("2006-01-02T15:04:05Z07:00"),
	}

	if e.UserID != nil {
		userIDStr := e.UserID.String()
		dto.UserID = &userIDStr
	}

	if e.UserType != nil {
		dto.UserType = e.UserType
	}

	if e.ProcessedAt != nil {
		processedStr := e.ProcessedAt.Format("2006-01-02T15:04:05Z07:00")
		dto.ProcessedAt = &processedStr
	}

	// Convert payload bytes to map. Payloads may be stored as a direct JSON
	// object or as a JSON string containing serialized JSON (double-encoded),
	// matching the tolerance used by the outbox ingestors.
	if len(e.Payload) > 0 {
		if err := json.Unmarshal(e.Payload, &dto.Payload); err != nil {
			var payloadStr string
			if err2 := json.Unmarshal(e.Payload, &payloadStr); err2 == nil {
				if err3 := json.Unmarshal([]byte(payloadStr), &dto.Payload); err3 != nil {
					logger.Debug("Failed to unmarshal event payload for DTO",
						zap.String("event_id", e.EventID.String()),
						zap.Error(err3))
				}
			} else {
				logger.Debug("Failed to unmarshal event payload for DTO",
					zap.String("event_id", e.EventID.String()),
					zap.Error(err))
			}
		}
	}

	return dto
}

// GetEvents godoc
// @Summary List events with optional filters
// @Tags Events
// @Security BearerAuth
// @Param sourceService query string false "Filter by source service"
// @Param eventType query string false "Filter by event type"
// @Param userId query string false "Filter by user ID"
// @Param page query int false "Page number"
// @Param pageSize query int false "Page size (1-100)"
// @Success 200 {object} PaginatedEventResponse
// @Failure 400 {object} map[string]interface{}
// @Router /api/v1/events [get]
func (h *EventQueryHandler) GetEvents(c *gin.Context) {
	// Get authenticated user ID from context
	authUserID, exists := c.Get("userID")
	if !exists {
		c.JSON(http.StatusUnauthorized, gin.H{"error": "unauthorized", "message": "User not authenticated"})
		return
	}

	// Parse query parameters
	sourceService := c.Query("sourceService")
	eventType := c.Query("eventType")
	userIDStr := c.Query("userId")
	page, _ := strconv.Atoi(c.DefaultQuery("page", "1"))
	pageSize, _ := strconv.Atoi(c.DefaultQuery("pageSize", "20"))

	// Validate pagination
	if page < 1 {
		page = 1
	}
	if pageSize < 1 || pageSize > 100 {
		pageSize = 20
	}

	offset := (page - 1) * pageSize

	// Security: Check if user is admin/system
	userType, _ := c.Get("userType")
	isAdmin := userType == "admin" || userType == "system"

	var events []entities.Event
	var total int64
	var err error

	// Determine which query to use based on filters
	if userIDStr != "" {
		// Filter by user ID
		userID, parseErr := uuid.Parse(userIDStr)
		if parseErr != nil {
			c.JSON(http.StatusBadRequest, gin.H{
				"error":   "invalid_user_id",
				"message": "Invalid user ID format",
			})
			return
		}

		// Security: Non-admin users can only query their own events
		if !isAdmin && userID.String() != authUserID.(uuid.UUID).String() {
			c.JSON(http.StatusForbidden, gin.H{
				"error":   "forbidden",
				"message": "You can only query your own events",
			})
			return
		}

		// Apply optional eventType/sourceService filters within the user scope
		var et, ss *string
		if eventType != "" {
			et = &eventType
		}
		if sourceService != "" {
			ss = &sourceService
		}
		if et != nil || ss != nil {
			events, total, err = h.eventRepo.GetByUserIDWithFilters(c.Request.Context(), userID, et, ss, pageSize, offset)
		} else {
			events, total, err = h.eventRepo.GetByUserID(c.Request.Context(), userID, pageSize, offset)
		}
	} else if eventType != "" {
		// Filter by event type
		if !isAdmin {
			// Non-admin: apply eventType filter within own user scope
			userID := authUserID.(uuid.UUID)
			events, total, err = h.eventRepo.GetByUserIDWithFilters(c.Request.Context(), userID, &eventType, nil, pageSize, offset)
		} else {
			events, total, err = h.eventRepo.GetByEventType(c.Request.Context(), eventType, pageSize, offset)
		}
	} else if sourceService != "" {
		// Filter by source service
		if !isAdmin {
			// Non-admin: apply sourceService filter within own user scope
			userID := authUserID.(uuid.UUID)
			events, total, err = h.eventRepo.GetByUserIDWithFilters(c.Request.Context(), userID, nil, &sourceService, pageSize, offset)
		} else {
			events, total, err = h.eventRepo.GetBySourceService(c.Request.Context(), sourceService, pageSize, offset)
		}
	} else {
		// No filters - get all events
		// Security: Non-admin users can only see their own events
		if !isAdmin {
			userID := authUserID.(uuid.UUID)
			events, total, err = h.eventRepo.GetByUserID(c.Request.Context(), userID, pageSize, offset)
		} else {
			// Admin users need at least one filter
			c.JSON(http.StatusBadRequest, gin.H{
				"error":   "missing_filter",
				"message": "At least one filter (sourceService, eventType, or userId) is required for admin users",
			})
			return
		}
	}

	if err != nil {
		logger.Error("Failed to retrieve events",
			zap.String("user_id", authUserID.(uuid.UUID).String()),
			zap.String("user_type", userType.(string)),
			zap.String("source_service", sourceService),
			zap.String("event_type", eventType),
			zap.String("user_id_filter", userIDStr),
			zap.Int("page", page),
			zap.Int("page_size", pageSize),
			zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve events",
		})
		return
	}

	// Convert to DTOs
	items := make([]EventResponseDTO, len(events))
	for i, e := range events {
		items[i] = h.convertToDTO(&e)
	}

	totalPages := int(total) / pageSize
	if int(total)%pageSize > 0 {
		totalPages++
	}

	c.JSON(http.StatusOK, PaginatedEventResponse{
		Data:       items,
		Total:      total,
		Page:       page,
		PageSize:   pageSize,
		TotalPages: totalPages,
	})
}

// GetEventByID godoc
// @Summary Get a specific event by ID
// @Tags Events
// @Security BearerAuth
// @Param eventId path string true "Event UUID"
// @Success 200 {object} EventResponseDTO
// @Failure 404 {object} map[string]interface{}
// @Router /api/v1/events/{eventId} [get]
func (h *EventQueryHandler) GetEventByID(c *gin.Context) {
	// Get authenticated user ID from context
	authUserID, exists := c.Get("userID")
	if !exists {
		c.JSON(http.StatusUnauthorized, gin.H{"error": "unauthorized", "message": "User not authenticated"})
		return
	}

	eventIDStr := c.Param("eventId")
	eventID, err := uuid.Parse(eventIDStr)
	if err != nil {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "invalid_event_id",
			"message": "Invalid event ID format",
		})
		return
	}

	event, err := h.eventRepo.GetByEventID(c.Request.Context(), eventID)
	if err != nil {
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve event",
		})
		return
	}

	if event == nil {
		c.JSON(http.StatusNotFound, gin.H{
			"error":   "not_found",
			"message": "Event not found",
		})
		return
	}

	// Security: Users can only view their own events unless they are admin.
	// Events without a userId (system/broadcast events) are admin-only.
	userType, _ := c.Get("userType")
	isAdmin := userType == "admin" || userType == "system"

	if !isAdmin && (event.UserID == nil || event.UserID.String() != authUserID.(uuid.UUID).String()) {
		c.JSON(http.StatusForbidden, gin.H{
			"error":   "forbidden",
			"message": "You can only view your own events",
		})
		return
	}

	c.JSON(http.StatusOK, h.convertToDTO(event))
}
