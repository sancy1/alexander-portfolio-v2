// File: internal/application/workers/auth_outbox_ingestor.go
// Purpose: Polls auth-service for pending outbox messages and ingests them into inbox
// Layer: Application Workers

package workers

import (
	"bytes"
	"context"
	"encoding/json"
	"fmt"
	"io"
	"net/http"
	"strings"
	"time"

	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/dto"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// EventProcessor defines the notification processing entry point for inboxed events.
type EventProcessor interface {
	ProcessEvent(ctx context.Context, envelope *dto.EventEnvelope) error
}

// InboxRepositoryInterface defines inbox operations for idempotency
type InboxRepositoryInterface interface {
	// InsertIfNotExists inserts an event if it doesn't already exist (by EventId)
	// Returns true if inserted, false if already exists (duplicate)
	InsertIfNotExists(ctx context.Context, event *entities.InboxMessage) (bool, error)
	GetUnprocessed(ctx context.Context, limit int) ([]entities.InboxMessage, error)
	MarkAsProcessed(ctx context.Context, eventID uuid.UUID) error
}

// AuthOutboxResponse represents the response from authservice's /api/outbox/pending endpoint
type AuthOutboxResponse struct {
	Messages []OutboxMessageDto `json:"messages"`
	Count    int                `json:"count"`
}

// OutboxMessageDto represents an outbox message from authservice
type OutboxMessageDto struct {
	ID         uuid.UUID `json:"id"`
	EventType  string    `json:"eventType"`
	RoutingKey string    `json:"routingKey"`
	Payload    string    `json:"payload"`
	CreatedAt  time.Time `json:"createdAt"`
}

// AckRequest represents the request to authservice's /api/outbox/ack endpoint
type AckRequest struct {
	MessageIds []uuid.UUID `json:"messageIds"`
}

// AuthOutboxIngestorService polls authservice for pending outbox messages and ingests them
type AuthOutboxIngestorService struct {
	inboxRepo      InboxRepositoryInterface
	eventProcessor EventProcessor
	authServiceURL string
	apiKey         string
	interval       time.Duration
	batchSize      int
	httpClient     *http.Client
}

// NewAuthOutboxIngestorService creates a new auth outbox ingestor service
func NewAuthOutboxIngestorService(
	inboxRepo InboxRepositoryInterface,
	eventProcessor EventProcessor,
	authServiceURL string,
	apiKey string,
	interval time.Duration,
	batchSize int,
) *AuthOutboxIngestorService {
	return &AuthOutboxIngestorService{
		inboxRepo:      inboxRepo,
		eventProcessor: eventProcessor,
		authServiceURL: authServiceURL,
		apiKey:         apiKey,
		interval:       interval,
		batchSize:      batchSize,
		httpClient: &http.Client{
			Timeout: 30 * time.Second,
		},
	}
}

// Start begins the polling loop
func (s *AuthOutboxIngestorService) Start(ctx context.Context) {
	ticker := time.NewTicker(s.interval)
	defer ticker.Stop()

	logger.Info("Auth outbox ingestor service started",
		zap.String("auth_service_url", s.authServiceURL),
		zap.Duration("interval", s.interval),
		zap.Int("batch_size", s.batchSize))

	for {
		select {
		case <-ctx.Done():
			logger.Info("Auth outbox ingestor service stopping gracefully")
			return
		case <-ticker.C:
			s.pollAndIngest(ctx)
		}
	}
}

// pollAndIngest polls authservice for pending messages and ingests them
func (s *AuthOutboxIngestorService) pollAndIngest(ctx context.Context) {
	if s.eventProcessor != nil {
		s.processInboxBacklog(ctx)
	}

	// Fetch pending messages from authservice
	messages, err := s.fetchPendingMessages(ctx)
	if err != nil {
		logger.Error("Failed to fetch pending messages from authservice", zap.Error(err))
		return
	}

	if len(messages) == 0 {
		return
	}

	logger.Debug("Fetched pending messages from authservice", zap.Int("count", len(messages)))

	// Ingest messages into inbox (with idempotency check)
	var successfullyIngested []uuid.UUID
	for _, msg := range messages {
		inboxMsg := &entities.InboxMessage{
			EventID:    msg.ID,
			EventType:  msg.EventType,
			RoutingKey: msg.RoutingKey,
			Payload:    []byte(msg.Payload),
			ReceivedAt: time.Now(),
		}

		inserted, err := s.inboxRepo.InsertIfNotExists(ctx, inboxMsg)
		if err != nil {
			logger.Error("Failed to insert message into inbox",
				zap.String("event_id", msg.ID.String()),
				zap.Error(err))
			continue
		}

		if inserted {
			successfullyIngested = append(successfullyIngested, msg.ID)
			logger.Debug("Message ingested into inbox", zap.String("event_id", msg.ID.String()))
			if s.eventProcessor != nil {
				if err := s.processInboxMessage(ctx, inboxMsg); err != nil {
					logger.Error("Failed to process newly ingested inbox message",
						zap.String("event_id", msg.ID.String()),
						zap.Error(err))
				}
			}
		} else {
			logger.Debug("Message already exists in inbox (duplicate)", zap.String("event_id", msg.ID.String()))
			// Still acknowledge duplicates to avoid reprocessing
			successfullyIngested = append(successfullyIngested, msg.ID)
		}
	}

	// Acknowledge processed messages to authservice
	if len(successfullyIngested) > 0 {
		if err := s.acknowledgeMessages(ctx, successfullyIngested); err != nil {
			logger.Error("Failed to acknowledge messages to authservice",
				zap.Int("count", len(successfullyIngested)),
				zap.Error(err))
		} else {
			logger.Info("Acknowledged messages to authservice", zap.Int("count", len(successfullyIngested)))
		}
	}
}

// processInboxBacklog processes any unprocessed inbox messages
func (s *AuthOutboxIngestorService) processInboxBacklog(ctx context.Context) {
	if s.eventProcessor == nil {
		return // No processor available
	}
	messages, err := s.inboxRepo.GetUnprocessed(ctx, s.batchSize)
	if err != nil {
		logger.Error("Failed to fetch unprocessed inbox backlog", zap.Error(err))
		return
	}
	if len(messages) > 0 {
		logger.Debug("Processing unprocessed inbox backlog", zap.Int("count", len(messages)))
	}
	for _, msg := range messages {
		if err := s.processInboxMessage(ctx, &msg); err != nil {
			logger.Error("Failed to process inbox backlog entry",
				zap.String("event_id", msg.EventID.String()),
				zap.Error(err))
			continue
		}
	}
}

// processInboxMessage processes a single inbox message
func (s *AuthOutboxIngestorService) processInboxMessage(ctx context.Context, msg *entities.InboxMessage) error {
	if s.eventProcessor == nil {
		return nil
	}

	envelope, err := s.toEventEnvelope(msg)
	if err != nil {
		// Handle skip errors gracefully (e.g., events without userId like failed logins)
		if strings.Contains(err.Error(), "SKIP:") {
			logger.Debug("Skipping event without userId",
				zap.String("event_id", msg.EventID.String()),
				zap.String("event_type", msg.EventType))

			// Mark as processed to prevent infinite retry loop
			if markErr := s.inboxRepo.MarkAsProcessed(ctx, msg.EventID); markErr != nil {
				return fmt.Errorf("failed to mark skipped message as processed: %w", markErr)
			}
			return nil
		}
		return fmt.Errorf("failed to build event envelope: %w", err)
	}

	if err := s.eventProcessor.ProcessEvent(ctx, envelope); err != nil {
		return fmt.Errorf("failed to process event envelope: %w", err)
	}

	if err := s.inboxRepo.MarkAsProcessed(ctx, msg.EventID); err != nil {
		return fmt.Errorf("failed to mark inbox message processed: %w", err)
	}

	logger.Debug("Inbox message processed into notification record",
		zap.String("event_id", msg.EventID.String()),
		zap.String("event_type", msg.EventType))
	return nil
}

// toEventEnvelope converts an inbox message to an event envelope
func (s *AuthOutboxIngestorService) toEventEnvelope(msg *entities.InboxMessage) (*dto.EventEnvelope, error) {
	var payload map[string]interface{}
	if len(msg.Payload) > 0 {
		if err := json.Unmarshal(msg.Payload, &payload); err != nil {
			return nil, fmt.Errorf("invalid payload JSON: %w", err)
		}
	}

	// Extract userId from root level or nested "payload" field
	userID := extractStringField(payload, "userId", "user_id")
	if userID == nil {
		if nested, ok := payload["payload"].(map[string]interface{}); ok {
			userID = extractStringField(nested, "userId", "user_id")
		}
	}

	userType := extractStringField(payload, "userType", "user_type")
	if userType == nil {
		switch {
		case strings.HasPrefix(msg.EventType, "admin."):
			userType = strPtr("admin")
		case strings.HasPrefix(msg.EventType, "social.") || strings.Contains(msg.EventType, "user."):
			userType = strPtr("social-user")
		default:
			userType = strPtr("system")
		}
	}
	userType = normalizeUserType(userType)

	// If no userId, return a special SKIP error so worker can safely mark it processed
	if userID == nil {
		logger.Warn("Event has no userId, marking as processed and skipping",
			zap.String("event_id", msg.EventID.String()),
			zap.String("event_type", msg.EventType))
		return nil, fmt.Errorf("SKIP: event has no userId")
	}

	env := &dto.EventEnvelope{
		EventID:       msg.EventID.String(),
		EventType:     msg.EventType,
		SourceService: "auth-service",
		Timestamp:     msg.ReceivedAt,
		Version:       "1.0",
		UserID:        userID,
		UserType:      userType,
		Payload:       msg.Payload,
	}
	return env, nil
}

// extractStringField extracts a string field from a payload map
func extractStringField(payload map[string]interface{}, keys ...string) *string {
	if len(payload) == 0 {
		return nil
	}
	for _, key := range keys {
		if value, ok := payload[key]; ok {
			if s, ok := value.(string); ok && s != "" {
				return &s
			}
		}
	}
	return nil
}

// strPtr returns a pointer to a string
func strPtr(s string) *string {
	return &s
}

// fetchPendingMessages fetches pending messages from authservice
func (s *AuthOutboxIngestorService) fetchPendingMessages(ctx context.Context) ([]OutboxMessageDto, error) {
	url := fmt.Sprintf("%s/api/outbox/pending?limit=%d", s.authServiceURL, s.batchSize)

	req, err := http.NewRequestWithContext(ctx, http.MethodGet, url, nil)
	if err != nil {
		return nil, fmt.Errorf("failed to create request: %w", err)
	}

	req.Header.Set("X-Api-Key", s.apiKey)
	req.Header.Set("Content-Type", "application/json")

	resp, err := s.httpClient.Do(req)
	if err != nil {
		return nil, fmt.Errorf("failed to fetch pending messages: %w", err)
	}
	defer func() {
		io.Copy(io.Discard, resp.Body)
		resp.Body.Close()
	}()

	if resp.StatusCode != http.StatusOK {
		body, _ := io.ReadAll(resp.Body)
		return nil, fmt.Errorf("unexpected status code %d: %s", resp.StatusCode, string(body))
	}

	var response AuthOutboxResponse
	if err := json.NewDecoder(resp.Body).Decode(&response); err != nil {
		return nil, fmt.Errorf("failed to decode response: %w", err)
	}

	return response.Messages, nil
}

// acknowledgeMessages acknowledges processed messages to authservice
func (s *AuthOutboxIngestorService) acknowledgeMessages(ctx context.Context, messageIds []uuid.UUID) error {
	url := fmt.Sprintf("%s/api/outbox/ack", s.authServiceURL)

	body, err := json.Marshal(AckRequest{MessageIds: messageIds})
	if err != nil {
		return fmt.Errorf("failed to marshal ack request: %w", err)
	}

	req, err := http.NewRequestWithContext(ctx, "POST", url, bytes.NewReader(body))
	if err != nil {
		return fmt.Errorf("failed to create request: %w", err)
	}

	req.Header.Set("X-Api-Key", s.apiKey)
	req.Header.Set("Content-Type", "application/json")

	resp, err := s.httpClient.Do(req)
	if err != nil {
		return fmt.Errorf("failed to acknowledge messages: %w", err)
	}
	defer resp.Body.Close()

	if resp.StatusCode != http.StatusOK {
		body, _ := io.ReadAll(resp.Body)
		return fmt.Errorf("unexpected status code %d: %s", resp.StatusCode, string(body))
	}

	return nil
}