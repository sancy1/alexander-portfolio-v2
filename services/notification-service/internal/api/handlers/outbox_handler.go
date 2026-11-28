// File: internal/api/handlers/outbox_handler.go
package handlers

import (
	"context"
	"net/http"
	"strconv"

	"github.com/gin-gonic/gin"
	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/api/middleware"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// OutboxRepositoryInterface defines outbox operations for consumer-aware endpoints
type OutboxRepositoryInterface interface {
	GetPendingForConsumer(ctx context.Context, consumerID string, limit int) ([]entities.OutboxMessage, error)
	MarkAsProcessedForConsumer(ctx context.Context, messageID uuid.UUID, consumerID string) error
	MarkAsFailedForConsumer(ctx context.Context, messageID uuid.UUID, consumerID string, err error) error
	GetConsumerStatus(ctx context.Context, consumerID string) (map[string]interface{}, error)
}

// OutboxHandler handles consumer-aware outbox endpoints
type OutboxHandler struct {
	repo OutboxRepositoryInterface
}

// allowedConsumers is the trust boundary for the consumer identifier: only
// registered downstream services may poll or ack, preventing one consumer
// from impersonating another and suppressing its event delivery.
var allowedConsumers = map[string]struct{}{
	"landing-page-service": {},
}

const maxAckBatchSize = 500
const maxConsumerLength = 100

func isAllowedConsumer(consumer string) bool {
	if len(consumer) > maxConsumerLength {
		return false
	}
	_, ok := allowedConsumers[consumer]
	return ok
}

// NewOutboxHandler creates a new outbox handler
func NewOutboxHandler(repo OutboxRepositoryInterface) *OutboxHandler {
	return &OutboxHandler{repo: repo}
}

// PendingMessageDto represents a pending outbox message for consumers
type PendingMessageDto struct {
	ID         uuid.UUID `json:"id"`
	EventType  string    `json:"eventType"`
	RoutingKey string    `json:"routingKey"`
	Payload    string    `json:"payload"`
	CreatedAt  string    `json:"createdAt"`
}

// PendingResponse represents the response for pending messages
type PendingResponse struct {
	Messages []PendingMessageDto `json:"messages"`
	Count    int                 `json:"count"`
}

// AckRequest represents the request to acknowledge messages
type AckRequest struct {
	Consumer   string      `json:"consumer"`
	MessageIds []uuid.UUID `json:"messageIds" binding:"required"`
}

// AckResponse represents the response for acknowledgment
type AckResponse struct {
	Acknowledged int `json:"acknowledged"`
}

// resolveConsumer binds the requested consumer to the authenticated caller
// identity. Per-consumer keys are bound to their identity: a mismatch is
// rejected, and an omitted consumer defaults to the bound identity.
// Returns "" when the request must be rejected.
func resolveConsumer(c *gin.Context, requested string) string {
	identity := middleware.CallerIdentity(c)
	if identity == "" {
		return requested // legacy shared key — allowlist check applies downstream
	}
	if requested != "" && requested != identity {
		logger.Warn("Consumer identity mismatch",
			zap.String("bound", identity),
			zap.String("requested", requested),
			zap.String("client_ip", c.ClientIP()))
		return ""
	}
	return identity
}

// GetPending handles GET /api/outbox/pending?consumer=X&limit=N
// Returns pending messages for a specific consumer
func (h *OutboxHandler) GetPending(c *gin.Context) {
	consumerID := resolveConsumer(c, c.Query("consumer"))
	if consumerID == "" {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "consumer_required",
			"message": "consumer query parameter is required and must match the caller identity",
		})
		return
	}
	if !isAllowedConsumer(consumerID) {
		logger.Warn("Rejected outbox poll for unknown consumer",
			zap.String("consumer", consumerID),
			zap.String("client_ip", c.ClientIP()))
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "unknown_consumer",
			"message": "Unknown consumer",
		})
		return
	}

	limitStr := c.DefaultQuery("limit", "20")
	limit, err := strconv.Atoi(limitStr)
	if err != nil || limit <= 0 {
		limit = 20
	}
	if limit > 100 {
		limit = 100 // Max limit to prevent abuse
	}

	messages, err := h.repo.GetPendingForConsumer(c.Request.Context(), consumerID, limit)
	if err != nil {
		logger.Error("Failed to get pending messages for consumer",
			zap.String("consumer_id", consumerID),
			zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve pending messages",
		})
		return
	}

	// Convert to DTO
	dtos := make([]PendingMessageDto, len(messages))
	for i, msg := range messages {
		dtos[i] = PendingMessageDto{
			ID:         msg.ID,
			EventType:  msg.EventType,
			RoutingKey: msg.RoutingKey,
			Payload:    string(msg.Payload),
			CreatedAt:  msg.CreatedAt.Format("2006-01-02T15:04:05.000Z"),
		}
	}

	c.JSON(http.StatusOK, PendingResponse{
		Messages: dtos,
		Count:    len(dtos),
	})
}

// Acknowledge handles POST /api/outbox/ack
// Marks messages as processed for a specific consumer
func (h *OutboxHandler) Acknowledge(c *gin.Context) {
	var req AckRequest
	if err := c.ShouldBindJSON(&req); err != nil {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "invalid_request",
			"message": "Invalid request body: consumer and messageIds are required",
		})
		return
	}

	if len(req.MessageIds) == 0 {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "empty_message_ids",
			"message": "messageIds cannot be empty",
		})
		return
	}

	if len(req.MessageIds) > maxAckBatchSize {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "batch_too_large",
			"message": "messageIds cannot exceed 500 per request",
		})
		return
	}

	if !isAllowedConsumer(req.Consumer) && middleware.CallerIdentity(c) == "" {
		logger.Warn("Rejected outbox ack for unknown consumer",
			zap.String("consumer", req.Consumer),
			zap.String("client_ip", c.ClientIP()))
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "unknown_consumer",
			"message": "Unknown consumer",
		})
		return
	}

	// Bind consumer to the authenticated caller identity.
	bound := resolveConsumer(c, req.Consumer)
	if bound == "" {
		c.JSON(http.StatusForbidden, gin.H{
			"error":   "consumer_identity_mismatch",
			"message": "Consumer does not match the caller identity",
		})
		return
	}
	req.Consumer = bound

	acknowledged := 0
	for _, messageID := range req.MessageIds {
		err := h.repo.MarkAsProcessedForConsumer(c.Request.Context(), messageID, req.Consumer)
		if err != nil {
			logger.Error("Failed to mark message as processed for consumer",
				zap.String("message_id", messageID.String()),
				zap.String("consumer_id", req.Consumer),
				zap.Error(err))
			// Continue processing other messages
			continue
		}
		acknowledged++
	}

	logger.Info("Messages acknowledged for consumer",
		zap.String("consumer_id", req.Consumer),
		zap.Int("acknowledged", acknowledged),
		zap.Int("total", len(req.MessageIds)))

	c.JSON(http.StatusOK, AckResponse{Acknowledged: acknowledged})
}

// GetConsumerStatus handles GET /api/outbox/status?consumer=X
// Returns processing status for a specific consumer
func (h *OutboxHandler) GetConsumerStatus(c *gin.Context) {
	consumerID := resolveConsumer(c, c.Query("consumer"))
	if consumerID == "" {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "consumer_required",
			"message": "consumer query parameter is required and must match the caller identity",
		})
		return
	}
	if !isAllowedConsumer(consumerID) {
		c.JSON(http.StatusBadRequest, gin.H{
			"error":   "unknown_consumer",
			"message": "Unknown consumer",
		})
		return
	}

	status, err := h.repo.GetConsumerStatus(c.Request.Context(), consumerID)
	if err != nil {
		logger.Error("Failed to get consumer status",
			zap.String("consumer_id", consumerID),
			zap.Error(err))
		c.JSON(http.StatusInternalServerError, gin.H{
			"error":   "internal_error",
			"message": "Failed to retrieve consumer status",
		})
		return
	}

	c.JSON(http.StatusOK, status)
}
