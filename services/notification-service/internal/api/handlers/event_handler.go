// File: internal/api/handlers/event_handler.go
package handlers

import (
	"context"
	"fmt"
	"net/http"

	"github.com/gin-gonic/gin"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/api/middleware"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/dto"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// maxIngestBodyBytes caps the ingest request body to prevent memory exhaustion
// from oversized or malicious event payloads.
const maxIngestBodyBytes = 512 * 1024 // 512 KiB

// EventProcessor defines the interface for mapping boundary incoming envelopes
type EventProcessor interface {
	ProcessEvent(ctx context.Context, envelope *dto.EventEnvelope) error
}

// EventHandler bridges boundary message adapters directly to the application service engine
type EventHandler struct {
	processor EventProcessor
}

// NewEventHandler creates a new instance of EventHandler
func NewEventHandler(processor EventProcessor) *EventHandler {
	return &EventHandler{
		processor: processor,
	}
}

// Handle processes a raw Kafka message envelope through our decoupled handler pattern
func (h *EventHandler) Handle(ctx context.Context, envelope *dto.EventEnvelope) error {
	logger.Debug("EventHandler boundary routing incoming message envelope packet",
		zap.String("eventId", envelope.EventID),
		zap.String("eventType", envelope.EventType),
		zap.String("sourceService", envelope.SourceService))

	return h.processor.ProcessEvent(ctx, envelope)
}

// IngestRequestHandler exposes the HTTP event ingest endpoint for direct API-based inter-service delivery.
type IngestRequestHandler struct {
	processor EventProcessor
}

func NewEventIngestHandler(processor EventProcessor) *IngestRequestHandler {
	return &IngestRequestHandler{processor: processor}
}

// Ingest godoc
// @Summary Accept an event envelope from another service over HTTP
// @Description Inserts and processes an event envelope that was delivered through the API-based outbox pull model.
// @Tags Events
// @Accept json
// @Produce json
// @Param event body dto.EventEnvelope true "Event envelope payload"
// @Success 202 {object} map[string]string
// @Failure 400 {object} map[string]string
// @Failure 500 {object} map[string]string
// @Router /api/v1/events/ingest [post]
func (h *IngestRequestHandler) Ingest(c *gin.Context) {
	// Event ingest is reserved for producers (auth-service, ai-search-service). Per-consumer keys
	// are bound to their identity; the legacy shared key is accepted during
	// migration. Any other bound identity is rejected.
	if identity := middleware.CallerIdentity(c); identity != "" && identity != "auth-service" && identity != "ai-search-service" {
		logger.Warn("Rejected event ingest from non-producer identity",
			zap.String("identity", identity),
			zap.String("client_ip", c.ClientIP()))
		c.JSON(http.StatusForbidden, gin.H{"error": "forbidden", "message": "Caller is not a registered event producer"})
		return
	}

	c.Request.Body = http.MaxBytesReader(c.Writer, c.Request.Body, maxIngestBodyBytes)

	var envelope dto.EventEnvelope
	if err := c.ShouldBindJSON(&envelope); err != nil {
		c.JSON(http.StatusBadRequest, gin.H{"error": "invalid event envelope", "details": "malformed or oversized request body"})
		return
	}

	if err := validateEnvelope(&envelope); err != nil {
		c.JSON(http.StatusBadRequest, gin.H{"error": "invalid event envelope", "details": err.Error()})
		return
	}

	if err := h.processor.ProcessEvent(c.Request.Context(), &envelope); err != nil {
		logger.Error("Event ingest processing failed",
			zap.String("eventId", envelope.EventID),
			zap.String("eventType", envelope.EventType),
			zap.String("sourceService", envelope.SourceService),
			zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{"error": "failed to process event", "eventId": envelope.EventID})
		return
	}

	c.JSON(http.StatusAccepted, gin.H{"status": "accepted", "eventId": envelope.EventID})
}

// validateEnvelope enforces required fields on inbound event envelopes.
func validateEnvelope(e *dto.EventEnvelope) error {
	if e.EventID == "" {
		return fmt.Errorf("eventId is required")
	}
	if e.EventType == "" {
		return fmt.Errorf("eventType is required")
	}
	if e.SourceService == "" {
		return fmt.Errorf("sourceService is required")
	}
	return nil
}
