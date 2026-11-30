// File: internal/application/workers/generic_outbox_ingestor.go
// Purpose: Generic outbox ingestor that can poll any service's outbox endpoint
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

// ServiceConfig represents configuration for a single service to poll
type ServiceConfig struct {
	Name        string // Service name (e.g., "auth-service", "landing-page-service")
	URL         string // Base URL of the service
	APIKey      string // API key for authentication
	Enabled     bool   // Whether this service is enabled
	PathPrefix  string // API path prefix (e.g., "/api/v1" or "/api")
}

// NewsletterEventHandler handles email side-effects for newsletter events
// (e.g. blog.newsletter.*). Implemented by services.NewsletterEmailHandler.
type NewsletterEventHandler interface {
	HandleEvent(ctx context.Context, eventType string, payloadJSON string) error
}

// GenericOutboxIngestorService polls any service's outbox endpoint for pending events
type GenericOutboxIngestorService struct {
	inboxRepo          InboxRepositoryInterface
	eventRepo          EventRepositoryInterface
	eventProcessor     EventProcessor
	newsletterHandler  NewsletterEventHandler
	serviceConfig      ServiceConfig
	interval           time.Duration
	batchSize          int
	httpClient         *http.Client
}

// EventRepositoryInterface defines event store operations
type EventRepositoryInterface interface {
	InsertIfNotExists(ctx context.Context, event *entities.Event) (bool, error)
	MarkAsProcessed(ctx context.Context, eventID uuid.UUID) error
}

// NewGenericOutboxIngestorService creates a new generic outbox ingestor for a specific service
func NewGenericOutboxIngestorService(
	inboxRepo InboxRepositoryInterface,
	eventRepo EventRepositoryInterface,
	eventProcessor EventProcessor,
	serviceConfig ServiceConfig,
	interval time.Duration,
	batchSize int,
) *GenericOutboxIngestorService {
	return &GenericOutboxIngestorService{
		inboxRepo:      inboxRepo,
		eventRepo:      eventRepo,
		eventProcessor: eventProcessor,
		serviceConfig:  serviceConfig,
		interval:       interval,
		batchSize:      batchSize,
		httpClient: &http.Client{
			Timeout: 30 * time.Second,
		},
	}
}

// SetNewsletterHandler wires the optional newsletter email handler. Only
// meaningful for the blog-service ingestor.
func (s *GenericOutboxIngestorService) SetNewsletterHandler(h NewsletterEventHandler) {
	s.newsletterHandler = h
}

// Start begins the polling loop for this service
func (s *GenericOutboxIngestorService) Start(ctx context.Context) {
	if !s.serviceConfig.Enabled {
		logger.Info("Generic outbox ingestor disabled for service",
			zap.String("service", s.serviceConfig.Name))
		return
	}

	ticker := time.NewTicker(s.interval)
	defer ticker.Stop()

	logger.Info("Generic outbox ingestor service started",
		zap.String("service", s.serviceConfig.Name),
		zap.String("url", s.serviceConfig.URL),
		zap.Duration("interval", s.interval),
		zap.Int("batch_size", s.batchSize))

	for {
		select {
		case <-ctx.Done():
			logger.Info("Generic outbox ingestor service stopping gracefully",
				zap.String("service", s.serviceConfig.Name))
			return
		case <-ticker.C:
			s.pollAndIngest(ctx)
		}
	}
}

// pollAndIngest polls the service for pending messages and ingests them
func (s *GenericOutboxIngestorService) pollAndIngest(ctx context.Context) {
	if s.eventProcessor != nil {
		s.processInboxBacklog(ctx)
	}

	// Fetch pending messages from the service
	messages, err := s.fetchPendingMessages(ctx)
	if err != nil {
		logger.Error("Failed to fetch pending messages from service",
			zap.String("service", s.serviceConfig.Name),
			zap.Error(err))
		return
	}

	if len(messages) == 0 {
		return
	}

	logger.Debug("Fetched pending messages from service",
		zap.String("service", s.serviceConfig.Name),
		zap.Int("count", len(messages)))

	// Ingest messages into inbox (with idempotency check)
	var successfullyIngested []uuid.UUID
	for _, msg := range messages {
		// First, store the raw event in the central event store
		if s.eventRepo == nil {
			logger.Warn("eventRepo is nil, skipping event storage",
				zap.String("service", s.serviceConfig.Name),
				zap.String("event_id", msg.ID.String()))
		} else {
			event := s.toEventEntity(&msg)
			if event == nil {
				logger.Warn("toEventEntity returned nil, skipping event storage",
					zap.String("service", s.serviceConfig.Name),
					zap.String("event_id", msg.ID.String()),
					zap.String("event_type", msg.EventType))
			} else {
				logger.Debug("Attempting to insert event into central store",
					zap.String("service", s.serviceConfig.Name),
					zap.String("event_id", msg.ID.String()),
					zap.String("event_type", event.EventType),
					zap.String("source_service", event.SourceService),
					zap.Any("user_id", event.UserID))
				
				inserted, err := s.eventRepo.InsertIfNotExists(ctx, event)
				if err != nil {
					logger.Error("Failed to insert event into central store",
						zap.String("service", s.serviceConfig.Name),
						zap.String("event_id", msg.ID.String()),
						zap.Error(err))
					// Continue anyway - don't fail the whole batch
				} else if inserted {
					logger.Info("Event successfully stored in central event store",
						zap.String("service", s.serviceConfig.Name),
						zap.String("event_id", msg.ID.String()))
				} else {
					logger.Debug("Event already exists in central store (duplicate)",
						zap.String("service", s.serviceConfig.Name),
						zap.String("event_id", msg.ID.String()))
				}
			}
		}

		// Then, ingest into inbox for notification processing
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
				zap.String("service", s.serviceConfig.Name),
				zap.String("event_id", msg.ID.String()),
				zap.Error(err))
			continue
		}

		if inserted {
			successfullyIngested = append(successfullyIngested, msg.ID)
			logger.Debug("Message ingested into inbox",
				zap.String("service", s.serviceConfig.Name),
				zap.String("event_id", msg.ID.String()))
			if s.eventProcessor != nil {
				if err := s.processInboxMessage(ctx, inboxMsg); err != nil {
					logger.Error("Failed to process newly ingested inbox message",
						zap.String("service", s.serviceConfig.Name),
						zap.String("event_id", msg.ID.String()),
						zap.Error(err))
				}
			}
		} else {
			logger.Debug("Message already exists in inbox (duplicate)",
				zap.String("service", s.serviceConfig.Name),
				zap.String("event_id", msg.ID.String()))
			// Still acknowledge duplicates to avoid reprocessing
			successfullyIngested = append(successfullyIngested, msg.ID)
		}
	}

	// Acknowledge processed messages to the service
	if len(successfullyIngested) > 0 {
		if err := s.acknowledgeMessages(ctx, successfullyIngested); err != nil {
			logger.Error("Failed to acknowledge messages to service",
				zap.String("service", s.serviceConfig.Name),
				zap.Int("count", len(successfullyIngested)),
				zap.Error(err))
		} else {
			logger.Info("Acknowledged messages to service",
				zap.String("service", s.serviceConfig.Name),
				zap.Int("count", len(successfullyIngested)))
		}
	}
}

// processInboxBacklog processes any unprocessed inbox messages
func (s *GenericOutboxIngestorService) processInboxBacklog(ctx context.Context) {
	if s.eventProcessor == nil {
		return // No processor available
	}
	messages, err := s.inboxRepo.GetUnprocessed(ctx, s.batchSize)
	if err != nil {
		logger.Error("Failed to fetch unprocessed inbox backlog",
			zap.String("service", s.serviceConfig.Name),
			zap.Error(err))
		return
	}
	if len(messages) > 0 {
		logger.Debug("Processing unprocessed inbox backlog",
			zap.String("service", s.serviceConfig.Name),
			zap.Int("count", len(messages)))
	}
	for _, msg := range messages {
		if err := s.processInboxMessage(ctx, &msg); err != nil {
			logger.Error("Failed to process inbox backlog entry",
				zap.String("service", s.serviceConfig.Name),
				zap.String("event_id", msg.EventID.String()),
				zap.Error(err))
			continue
		}
	}
}

// processInboxMessage processes a single inbox message
func (s *GenericOutboxIngestorService) processInboxMessage(ctx context.Context, msg *entities.InboxMessage) error {
	// Newsletter email side-effects run independently of the in-app
	// notification pipeline — subscribers may not be platform users, and
	// email delivery must not depend on routing config rows existing.
	if s.newsletterHandler != nil && strings.HasPrefix(msg.EventType, "blog.newsletter.") {
		if err := s.newsletterHandler.HandleEvent(ctx, msg.EventType, string(msg.Payload)); err != nil {
			logger.Error("Newsletter email handling failed",
				zap.String("service", s.serviceConfig.Name),
				zap.String("event_id", msg.EventID.String()),
				zap.String("event_type", msg.EventType),
				zap.Error(err))
			// Non-fatal: the in-app pipeline still processes the event.
		}
	}

	if s.eventProcessor == nil {
		return nil
	}

	envelope, err := s.toEventEnvelope(msg)
	if err != nil {
		// Handle skip errors gracefully (e.g., events without userId)
		if strings.Contains(err.Error(), "SKIP:") {
			logger.Debug("Skipping event without userId",
				zap.String("service", s.serviceConfig.Name),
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

	// Mark event as processed in central event store
	if s.eventRepo != nil {
		if err := s.eventRepo.MarkAsProcessed(ctx, msg.EventID); err != nil {
			logger.Warn("Failed to mark event as processed in central store",
				zap.String("service", s.serviceConfig.Name),
				zap.String("event_id", msg.EventID.String()),
				zap.Error(err))
			// Don't fail the whole process - event is already stored
		}
	}

	logger.Debug("Inbox message processed into notification record",
		zap.String("service", s.serviceConfig.Name),
		zap.String("event_id", msg.EventID.String()),
		zap.String("event_type", msg.EventType))
	return nil
}

// toEventEntity converts an outbox message to an Event entity for central storage
func (s *GenericOutboxIngestorService) toEventEntity(msg *GenericOutboxMessageDto) *entities.Event {
	logger.Info("toEventEntity called",
		zap.String("service", s.serviceConfig.Name),
		zap.String("event_id", msg.ID.String()),
		zap.String("event_type", msg.EventType))
	
	// Parse payload - it might be a JSON string containing a JSON object
	var payload map[string]interface{}
	if len(msg.Payload) > 0 {
		// First try to unmarshal as a JSON object
		if err := json.Unmarshal([]byte(msg.Payload), &payload); err != nil {
			// If that fails, try to unmarshal as a JSON string first, then parse the string
			var payloadStr string
			if err2 := json.Unmarshal([]byte(msg.Payload), &payloadStr); err2 == nil {
				// Now parse the string as JSON
				if err3 := json.Unmarshal([]byte(payloadStr), &payload); err3 != nil {
					logger.Warn("Failed to parse payload string for event entity",
						zap.String("service", s.serviceConfig.Name),
						zap.String("event_id", msg.ID.String()),
						zap.Error(err3))
					return nil
				}
			} else {
				logger.Warn("Failed to parse payload for event entity",
					zap.String("service", s.serviceConfig.Name),
					zap.String("event_id", msg.ID.String()),
					zap.Error(err))
				return nil
			}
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

	// Extract sourceService from payload (defaults to service name)
	sourceService := extractStringField(payload, "sourceService", "source_service")
	if sourceService == nil {
		sourceService = strPtr(s.serviceConfig.Name)
	}

	// Parse userID to UUID if present
	var userIDPtr *uuid.UUID
	if userID != nil {
		if parsed, err := uuid.Parse(*userID); err == nil {
			userIDPtr = &parsed
		}
	}

	// Convert payload map back to bytes for storage
	payloadBytes, err := json.Marshal(payload)
	if err != nil {
		logger.Warn("Failed to marshal payload for event entity",
			zap.String("service", s.serviceConfig.Name),
			zap.String("event_id", msg.ID.String()),
			zap.Error(err))
		return nil
	}

	// Create event entity
	event := &entities.Event{
		ID:            uuid.New(),
		EventID:       msg.ID,
		EventType:     msg.EventType,
		SourceService: *sourceService,
		UserID:        userIDPtr,
		UserType:      userType,
		Payload:       payloadBytes,
		CreatedAt:     time.Now(),
	}

	return event
}

// toEventEnvelope converts an inbox message to an event envelope
func (s *GenericOutboxIngestorService) toEventEnvelope(msg *entities.InboxMessage) (*dto.EventEnvelope, error) {
	var payload map[string]interface{}
	if len(msg.Payload) > 0 {
		// First try to unmarshal as a JSON object
		if err := json.Unmarshal(msg.Payload, &payload); err != nil {
			// If that fails, try to unmarshal as a JSON string first, then parse the string
			var payloadStr string
			if err2 := json.Unmarshal(msg.Payload, &payloadStr); err2 == nil {
				// Now parse the string as JSON
				if err3 := json.Unmarshal([]byte(payloadStr), &payload); err3 != nil {
					return nil, fmt.Errorf("invalid payload JSON string: %w", err3)
				}
			} else {
				return nil, fmt.Errorf("invalid payload JSON: %w", err)
			}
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

	// Extract sourceService from payload (defaults to service name for backward compatibility)
	sourceService := extractStringField(payload, "sourceService", "source_service")
	if sourceService == nil {
		sourceService = strPtr(s.serviceConfig.Name)
	}

	// If no userId, return a special SKIP error so worker can safely mark it processed
	if userID == nil {
		// Log at INFO level for monitoring - this is expected for system/broadcast events
		logger.Info("Event has no userId - skipping notification creation",
			zap.String("service", s.serviceConfig.Name),
			zap.String("event_id", msg.EventID.String()),
			zap.String("event_type", msg.EventType),
			zap.String("reason", "system_or_broadcast_event"))
		return nil, fmt.Errorf("SKIP: event has no userId")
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

// fetchPendingMessages fetches pending messages from the service
func (s *GenericOutboxIngestorService) fetchPendingMessages(ctx context.Context) ([]GenericOutboxMessageDto, error) {
	pathPrefix := s.serviceConfig.PathPrefix
	if pathPrefix == "" {
		pathPrefix = "/api/v1" // Default to v1 for backward compatibility
	}
	url := fmt.Sprintf("%s%s/outbox/pending?consumer=notification-service&limit=%d", s.serviceConfig.URL, pathPrefix, s.batchSize)

	req, err := http.NewRequestWithContext(ctx, http.MethodGet, url, nil)
	if err != nil {
		return nil, fmt.Errorf("failed to create request: %w", err)
	}

	req.Header.Set("X-Api-Key", s.serviceConfig.APIKey)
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

	var response GenericOutboxResponse
	if err := json.NewDecoder(resp.Body).Decode(&response); err != nil {
		return nil, fmt.Errorf("failed to decode response: %w", err)
	}

	return response.Messages, nil
}

// acknowledgeMessages acknowledges processed messages to the service
func (s *GenericOutboxIngestorService) acknowledgeMessages(ctx context.Context, messageIds []uuid.UUID) error {
	pathPrefix := s.serviceConfig.PathPrefix
	if pathPrefix == "" {
		pathPrefix = "/api/v1" // Default to v1 for backward compatibility
	}
	url := fmt.Sprintf("%s%s/outbox/ack", s.serviceConfig.URL, pathPrefix)

	body, err := json.Marshal(GenericAckRequest{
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

	req.Header.Set("X-Api-Key", s.serviceConfig.APIKey)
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

// GenericOutboxResponse represents the response from a service's /api/v1/outbox/pending endpoint
type GenericOutboxResponse struct {
	Messages []GenericOutboxMessageDto `json:"messages"`
	Count    int                       `json:"count"`
}

// GenericOutboxMessageDto represents an outbox message from any service
type GenericOutboxMessageDto struct {
	ID         uuid.UUID `json:"id"`
	EventType  string    `json:"eventType"`
	RoutingKey string    `json:"routingKey"`
	Payload    string    `json:"payload"`
	CreatedAt  time.Time `json:"createdAt"`
}

// GenericAckRequest represents the request to a service's /api/v1/outbox/ack endpoint
type GenericAckRequest struct {
	Consumer   string      `json:"consumer"`
	MessageIds []uuid.UUID `json:"messageIds"`
}

// normalizeUserType maps legacy underscore-separated user type values
// (e.g. "social_user") to the canonical hyphenated form used by domain
// entities (e.g. "social-user"). Returns nil for nil input.
func normalizeUserType(userType *string) *string {
	if userType == nil {
		return nil
	}
	normalized := strings.ReplaceAll(strings.ToLower(strings.TrimSpace(*userType)), "_", "-")
	return &normalized
}

// Helper functions are defined in auth_outbox_ingestor.go to avoid duplication
