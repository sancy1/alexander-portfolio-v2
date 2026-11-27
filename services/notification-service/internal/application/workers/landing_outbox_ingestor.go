// File: internal/application/workers/landing_outbox_ingestor.go
// Purpose: Poll landing-page-service outbox and ingest events into notification-service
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

// LandingOutboxResponse represents the response from landing-page-service's /api/v1/outbox/pending endpoint
type LandingOutboxResponse struct {
	Messages []LandingOutboxMessageDto `json:"messages"`
	Count    int                       `json:"count"`
}

// LandingOutboxMessageDto represents an outbox message from landing-page-service
type LandingOutboxMessageDto struct {
	ID         uuid.UUID `json:"id"`
	EventType  string    `json:"eventType"`
	RoutingKey string    `json:"routingKey"`
	Payload    string    `json:"payload"`
	CreatedAt  time.Time `json:"createdAt"`
}

// LandingAckRequest represents the request to landing-page-service's /api/v1/outbox/ack endpoint
type LandingAckRequest struct {
	Consumer   string      `json:"consumer"`
	MessageIds []uuid.UUID `json:"messageIds"`
}

// LandingOutboxIngestorService polls landing-page-service for pending outbox messages and ingests them
type LandingOutboxIngestorService struct {
	inboxRepo       InboxRepositoryInterface
	eventProcessor  EventProcessor
	landingServiceURL string
	apiKey          string
	interval        time.Duration
	batchSize       int
	httpClient      *http.Client
}

// NewLandingOutboxIngestorService creates a new landing outbox ingestor service
func NewLandingOutboxIngestorService(
	inboxRepo InboxRepositoryInterface,
	eventProcessor EventProcessor,
	landingServiceURL string,
	apiKey string,
	interval time.Duration,
	batchSize int,
) *LandingOutboxIngestorService {
	return &LandingOutboxIngestorService{
		inboxRepo:         inboxRepo,
		eventProcessor:    eventProcessor,
		landingServiceURL: landingServiceURL,
		apiKey:            apiKey,
		interval:          interval,
		batchSize:         batchSize,
		httpClient: &http.Client{
			Timeout: 30 * time.Second,
		},
	}
}

// Start begins the polling loop
func (s *LandingOutboxIngestorService) Start(ctx context.Context) {
	ticker := time.NewTicker(s.interval)
	defer ticker.Stop()

	logger.Info("Landing outbox ingestor service started",
		zap.String("landing_service_url", s.landingServiceURL),
		zap.Duration("interval", s.interval),
		zap.Int("batch_size", s.batchSize))

	for {
		select {
		case <-ctx.Done():
			logger.Info("Landing outbox ingestor service stopping gracefully")
			return
		case <-ticker.C:
			s.pollAndIngest(ctx)
		}
	}
}

// pollAndIngest polls landing-page-service for pending messages and ingests them
func (s *LandingOutboxIngestorService) pollAndIngest(ctx context.Context) {
	if s.eventProcessor != nil {
		s.processInboxBacklog(ctx)
	}

	// Fetch pending messages from landing-page-service
	messages, err := s.fetchPendingMessages(ctx)
	if err != nil {
		logger.Error("Failed to fetch pending messages from landing-page-service", zap.Error(err))
		return
	}

	if len(messages) == 0 {
		return
	}

	logger.Debug("Fetched pending messages from landing-page-service", zap.Int("count", len(messages)))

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

	// Acknowledge processed messages to landing-page-service
	if len(successfullyIngested) > 0 {
		if err := s.acknowledgeMessages(ctx, successfullyIngested); err != nil {
			logger.Error("Failed to acknowledge messages to landing-page-service",
				zap.Int("count", len(successfullyIngested)),
				zap.Error(err))
		} else {
			logger.Info("Acknowledged messages to landing-page-service", zap.Int("count", len(successfullyIngested)))
		}
	}
}

// processInboxBacklog processes any unprocessed inbox messages
func (s *LandingOutboxIngestorService) processInboxBacklog(ctx context.Context) {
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
func (s *LandingOutboxIngestorService) processInboxMessage(ctx context.Context, msg *entities.InboxMessage) error {
	if s.eventProcessor == nil {
		return nil
	}

	envelope, err := s.toEventEnvelope(msg)
	if err != nil {
		// Handle skip errors gracefully (e.g., events without userId)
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
func (s *LandingOutboxIngestorService) toEventEnvelope(msg *entities.InboxMessage) (*dto.EventEnvelope, error) {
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

	// Extract sourceService from payload (defaults to landing-page-service for backward compatibility)
	sourceService := extractStringField(payload, "sourceService", "source_service")
	if sourceService == nil {
		sourceService = strPtr("landing-page-service")
	}

	env := &dto.EventEnvelope{
		EventID:       msg.EventID.String(),
		EventType:     msg.EventType,
		SourceService: *sourceService,
		Timestamp:     msg.ReceivedAt,
		Version:       "1.0",
		UserID:        userID,
		UserType:      userType,
		Payload:       msg.Payload,
	}
	return env, nil
}

// fetchPendingMessages fetches pending messages from landing-page-service
func (s *LandingOutboxIngestorService) fetchPendingMessages(ctx context.Context) ([]LandingOutboxMessageDto, error) {
	url := fmt.Sprintf("%s/api/v1/outbox/pending?consumer=notification-service&limit=%d", s.landingServiceURL, s.batchSize)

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

	var response LandingOutboxResponse
	if err := json.NewDecoder(resp.Body).Decode(&response); err != nil {
		return nil, fmt.Errorf("failed to decode response: %w", err)
	}

	return response.Messages, nil
}

// acknowledgeMessages acknowledges processed messages to landing-page-service
func (s *LandingOutboxIngestorService) acknowledgeMessages(ctx context.Context, messageIds []uuid.UUID) error {
	url := fmt.Sprintf("%s/api/v1/outbox/ack", s.landingServiceURL)

	body, err := json.Marshal(LandingAckRequest{
		Consumer:   "notification-service",
		MessageIds: messageIds,
	})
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
