// File: internal/application/services/event_processor.go
// Purpose: Process events and create notifications with proper error handling
// Layer: Application Services

package services

import (
	"context"
	"encoding/json"
	"fmt"
	"time"

	"github.com/google/uuid"
	"go.uber.org/zap"

	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/dto"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/cache"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
)

type NotificationRepositoryInterface interface {
	Create(ctx context.Context, notification *entities.Notification) error
	CreateWithOutbox(ctx context.Context, notification *entities.Notification, outboxMsg *entities.OutboxMessage) error
	GetByID(ctx context.Context, id uuid.UUID, userID uuid.UUID) (*entities.Notification, error)
	GetByUserID(ctx context.Context, userID uuid.UUID, limit, offset int) ([]entities.Notification, int64, error)
	GetUnreadCount(ctx context.Context, userID uuid.UUID) (int64, error)
	MarkAsRead(ctx context.Context, id uuid.UUID, userID uuid.UUID) error
	Archive(ctx context.Context, id uuid.UUID, userID uuid.UUID) error
	SoftDelete(ctx context.Context, id uuid.UUID, userID uuid.UUID) error
	Update(ctx context.Context, notification *entities.Notification) error
}

type RoutingRepositoryInterface interface {
	GetByServiceAndEvent(ctx context.Context, sourceService, eventType string) (*entities.EventRoutingConfig, error)
	GetAllActive(ctx context.Context) ([]entities.EventRoutingConfig, error)
}

type PreferenceRepositoryInterface interface {
	IsServiceMuted(ctx context.Context, userID uuid.UUID, service string) (bool, error)
	IsNotificationTypeMuted(ctx context.Context, userID uuid.UUID, notifType string) (bool, error)
	AreQuietHoursActive(ctx context.Context, userID uuid.UUID) (bool, error)
}

type OutboxRepositoryInterface interface {
	Create(ctx context.Context, message *entities.OutboxMessage) error
}

type RedisInboxInterface interface {
	AddToInbox(ctx context.Context, notification *entities.Notification) error
	GetInbox(ctx context.Context, userID uuid.UUID, limit int64) ([]*entities.Notification, error)
	IncrementUnreadCount(ctx context.Context, userID uuid.UUID) error
	GetUnreadCount(ctx context.Context, userID uuid.UUID) (int64, error)
	ResetUnreadCount(ctx context.Context, userID uuid.UUID) error
	SetNX(ctx context.Context, key string, value interface{}, ttl time.Duration) (bool, error)
	Delete(ctx context.Context, key string) error
}

type EventProcessor struct {
	notificationRepo NotificationRepositoryInterface
	routingRepo      RoutingRepositoryInterface
	preferenceRepo   PreferenceRepositoryInterface
	outboxRepo       OutboxRepositoryInterface
	redisInbox       RedisInboxInterface
	templateRenderer *TemplateRenderer
	rateLimiter      *RateLimiter
	deliveryTracker  DeliveryTrackerInterface
	idempotencyTTL   time.Duration
}

// DeliveryTrackerInterface records per-channel delivery lifecycle rows.
// Implemented by repositories.DeliveryRepository; optional so event processing
// still works when delivery tracking is not wired.
type DeliveryTrackerInterface interface {
	CreateBatch(ctx context.Context, deliveries []entities.NotificationDeliveryStatus) error
}

func NewEventProcessor(
	notificationRepo NotificationRepositoryInterface,
	routingRepo RoutingRepositoryInterface,
	preferenceRepo PreferenceRepositoryInterface,
	outboxRepo OutboxRepositoryInterface,
	redisClient *cache.RedisClient,
	templateRenderer *TemplateRenderer,
) *EventProcessor {
	var inbox RedisInboxInterface = noopRedisInbox{}
	if redisClient != nil && redisClient.GetClient() != nil {
		inbox = cache.NewNotificationCache(redisClient.GetClient())
	}

	logger.Info("EventProcessor initialized with production Redis cache engine active")

	return &EventProcessor{
		notificationRepo: notificationRepo,
		routingRepo:      routingRepo,
		preferenceRepo:   preferenceRepo,
		outboxRepo:       outboxRepo,
		redisInbox:       inbox,
		templateRenderer: templateRenderer,
		rateLimiter:      NewRateLimiter(redisClient),
		idempotencyTTL:   7 * 24 * time.Hour,
	}
}

// noopRedisInbox keeps event processing available when Redis is not configured.
type noopRedisInbox struct{}

func (noopRedisInbox) AddToInbox(context.Context, *entities.Notification) error { return nil }
func (noopRedisInbox) GetInbox(context.Context, uuid.UUID, int64) ([]*entities.Notification, error) {
	return []*entities.Notification{}, nil
}
func (noopRedisInbox) IncrementUnreadCount(context.Context, uuid.UUID) error    { return nil }
func (noopRedisInbox) GetUnreadCount(context.Context, uuid.UUID) (int64, error) { return 0, nil }
func (noopRedisInbox) ResetUnreadCount(context.Context, uuid.UUID) error        { return nil }
func (noopRedisInbox) SetNX(context.Context, string, interface{}, time.Duration) (bool, error) {
	return true, nil
}
func (noopRedisInbox) Delete(context.Context, string) error { return nil }

func (p *EventProcessor) SetRateLimiter(rateLimiter *RateLimiter) {
	p.rateLimiter = rateLimiter
}

// SetDeliveryTracker wires the optional per-channel delivery tracker.
func (p *EventProcessor) SetDeliveryTracker(tracker DeliveryTrackerInterface) {
	p.deliveryTracker = tracker
}

func (p *EventProcessor) ProcessEvent(ctx context.Context, envelope *dto.EventEnvelope) error {
	logger.Info("Processing event",
		zap.String("eventId", envelope.EventID),
		zap.String("eventType", envelope.EventType),
		zap.String("sourceService", envelope.SourceService),
	)

	// Step 1: Parse and Validate
	userID, err := p.validateAndExtractUserID(envelope)
	if err != nil {
		logger.Warn("Failed to validate user ID, skipping event",
			zap.String("eventId", envelope.EventID),
			zap.String("eventType", envelope.EventType),
			zap.Error(err))
		return nil
	}

	// Step 2: Idempotency Check
	processed, idemErr := p.checkIdempotency(ctx, envelope.EventID)
	if idemErr != nil {
		logger.Warn("Idempotency check returned error, continuing with event",
			zap.String("eventId", envelope.EventID),
			zap.Error(idemErr))
	}
	if processed {
		return nil
	}

	// We now hold the idempotency claim. If processing fails, release the claim
	// so the inbox backlog can retry — otherwise a transient failure would
	// silently drop the notification for the full idempotency TTL (7 days).
	if err := p.processEventClaimed(ctx, envelope, userID); err != nil {
		p.releaseIdempotencyClaim(ctx, envelope.EventID)
		return err
	}
	return nil
}

// processEventClaimed runs the post-idempotency pipeline. The caller owns the
// idempotency claim and must release it (via releaseIdempotencyClaim) on error.
func (p *EventProcessor) processEventClaimed(ctx context.Context, envelope *dto.EventEnvelope, userID uuid.UUID) error {
	// Step 3: Fetch Routing Config
	routing, err := p.fetchRoutingConfig(ctx, envelope)
	if err != nil {
		logger.Error("Failed to fetch routing config",
			zap.String("eventId", envelope.EventID),
			zap.Error(err))
		return err
	}
	if routing == nil {
		logger.Debug("No active routing config found, skipping event",
			zap.String("eventType", envelope.EventType))
		return nil
	}

	// Step 4: Parse Payload
	payload, err := p.parsePayload(envelope)
	if err != nil {
		logger.Error("Failed to parse payload",
			zap.String("eventId", envelope.EventID),
			zap.Error(err))
		return err
	}

	// Log the payload structure for debugging
	logger.Debug("Event payload parsed",
		zap.String("eventId", envelope.EventID),
		zap.Any("payloadKeys", getKeys(payload)))

	// Step 5: Check User Preferences
	// On error, fail the event so it is retried via the inbox backlog rather than
	// risking a notification to a user who explicitly muted this service/type.
	skip, err := p.checkUserMutes(ctx, userID, envelope.SourceService, routing.NotificationType)
	if err != nil {
		logger.Error("Failed to check user preferences, failing event for retry",
			zap.String("eventId", envelope.EventID),
			zap.String("userId", userID.String()),
			zap.Error(err))
		return err
	}
	if skip {
		logger.Debug("User has muted this service, skipping",
			zap.String("userId", userID.String()))
		return nil
	}

	// Step 6: Check Quiet Hours
	skip, err = p.checkQuietHours(ctx, userID)
	if err != nil {
		logger.Error("Failed to check quiet hours, failing event for retry",
			zap.String("eventId", envelope.EventID),
			zap.String("userId", userID.String()),
			zap.Error(err))
		return err
	}
	if skip {
		logger.Debug("Quiet hours active, skipping notification",
			zap.String("userId", userID.String()))
		return nil
	}

	// Step 7: Apply Rate Limiting
	// On limiter infrastructure error, fail the event for retry (fail-closed at the
	// processor level). A legitimate rate-limit hit (!allowed, no error) still skips.
	allowed, err := p.checkRateLimits(ctx, userID, envelope, routing)
	if err != nil {
		logger.Error("Rate limit check failed, failing event for retry",
			zap.String("eventId", envelope.EventID),
			zap.String("userId", userID.String()),
			zap.Error(err))
		return err
	}
	if !allowed {
		logger.Debug("Rate limit exceeded, skipping notification",
			zap.String("userId", userID.String()))
		return nil
	}

	// Step 8: Render Templates with proper error handling
	title, message, shortMessage, err := p.renderTemplatesSafe(routing, payload)
	if err != nil {
		logger.Error("Failed to render templates",
			zap.String("eventId", envelope.EventID),
			zap.String("eventType", envelope.EventType),
			zap.Error(err))
		return err
	}

	logger.Debug("Templates rendered successfully",
		zap.String("eventId", envelope.EventID),
		zap.String("title", title),
		zap.String("message", message))

	// Step 9 & 10: Create Notification Entity
	notification := p.buildNotification(userID, envelope, routing, title, message, shortMessage, payload)

	// Step 11 & 14: Save Notification and Create Outbox Record atomically.
	// Both writes commit in a single transaction so a notification can never
	// exist without its outbox footprint (or vice versa).
	outboxMsg, err := p.buildOutboxMessage(notification, envelope)
	if err != nil {
		logger.Error("Failed to build outbox message",
			zap.String("eventId", envelope.EventID),
			zap.Error(err))
		return err
	}

	if err := p.notificationRepo.CreateWithOutbox(ctx, notification, outboxMsg); err != nil {
		logger.Error("Failed to save notification and outbox record atomically",
			zap.String("eventId", envelope.EventID),
			zap.Error(err))
		return err
	}

	logger.Info("✅ Notification created successfully",
		zap.String("notificationId", notification.ID.String()),
		zap.String("eventId", envelope.EventID),
		zap.String("userId", userID.String()),
		zap.String("notificationType", routing.NotificationType))

	// Step 12: Add to Production Redis Real-Time User Inbox
	if err := p.addToRedisInbox(ctx, notification); err != nil {
		logger.Error("Production Redis cache insertion failed",
			zap.String("eventId", envelope.EventID),
			zap.Error(err))
	}

	// Step 13: Increment Unread Counter in Redis
	if err := p.incrementUnreadCounter(ctx, userID); err != nil {
		logger.Error("Failed to increment unread counter inside Redis engine",
			zap.String("eventId", envelope.EventID),
			zap.Error(err))
	}

	// Step 14: Record per-channel delivery lifecycle rows (best-effort observability)
	p.createDeliveryRecords(ctx, notification, routing, envelope)

	// Step 15: Relay event to notification's outbox for other consumers
	if err := p.relayEvent(ctx, envelope); err != nil {
		logger.Error("Failed to relay event to outbox",
			zap.String("eventId", envelope.EventID),
			zap.Error(err))
		// Don't fail the entire process if relay fails - notification was already created
	}

	return nil
}

// releaseIdempotencyClaim removes the idempotency marker so a failed event can
// be retried by the inbox backlog worker.
func (p *EventProcessor) releaseIdempotencyClaim(ctx context.Context, eventID string) {
	key := fmt.Sprintf("event:processed:%s", eventID)
	if err := p.redisInbox.Delete(ctx, key); err != nil {
		logger.Warn("Failed to release idempotency claim after processing error",
			zap.String("eventID", eventID),
			zap.Error(err))
	}
}

// Helper function to get keys from payload for debugging
func getKeys(payload map[string]interface{}) []string {
	keys := make([]string, 0, len(payload))
	for k := range payload {
		keys = append(keys, k)
	}
	return keys
}

func (p *EventProcessor) validateAndExtractUserID(envelope *dto.EventEnvelope) (uuid.UUID, error) {
	userID := envelope.GetUserID()
	if userID == nil {
		return uuid.Nil, fmt.Errorf("event has no user ID")
	}
	return *userID, nil
}

func (p *EventProcessor) checkIdempotency(ctx context.Context, eventID string) (bool, error) {
	key := fmt.Sprintf("event:processed:%s", eventID)
	success, err := p.redisInbox.SetNX(ctx, key, "1", p.idempotencyTTL)
	if err != nil {
		// If Redis fails, log but continue processing (don't skip)
		logger.Warn("Redis idempotency check failed, continuing with event",
			zap.String("eventID", eventID),
			zap.Error(err))
		return false, nil // Return false so event is NOT skipped
	}

	// If SetNX returns false, the key already exists (duplicate)
	if !success {
		logger.Debug("Duplicate event detected by Redis cache, skipping",
			zap.String("eventID", eventID))
		return true, nil
	}

	return false, nil
}

func (p *EventProcessor) fetchRoutingConfig(ctx context.Context, envelope *dto.EventEnvelope) (*entities.EventRoutingConfig, error) {
	routing, err := p.routingRepo.GetByServiceAndEvent(ctx, envelope.SourceService, envelope.EventType)
	if err != nil {
		if err.Error() == "ROUTING_NOT_FOUND" {
			return nil, nil
		}
		return nil, err
	}
	if routing == nil || !routing.IsActive {
		return nil, nil
	}
	return routing, nil
}

func (p *EventProcessor) parsePayload(envelope *dto.EventEnvelope) (map[string]interface{}, error) {
	var payload map[string]interface{}
	if err := json.Unmarshal(envelope.Payload, &payload); err != nil {
		return nil, fmt.Errorf("failed to parse payload: %w", err)
	}
	return payload, nil
}

func (p *EventProcessor) checkUserMutes(ctx context.Context, userID uuid.UUID, sourceService, notificationType string) (bool, error) {
	muted, err := p.preferenceRepo.IsServiceMuted(ctx, userID, sourceService)
	if err != nil {
		return false, err
	}
	if muted {
		return true, nil
	}
	muted, err = p.preferenceRepo.IsNotificationTypeMuted(ctx, userID, notificationType)
	if err != nil {
		return false, err
	}
	return muted, nil
}

func (p *EventProcessor) checkQuietHours(ctx context.Context, userID uuid.UUID) (bool, error) {
	return p.preferenceRepo.AreQuietHoursActive(ctx, userID)
}

func (p *EventProcessor) checkRateLimits(ctx context.Context, userID uuid.UUID, envelope *dto.EventEnvelope, routing *entities.EventRoutingConfig) (bool, error) {
	if p.rateLimiter == nil || routing == nil {
		return true, nil
	}
	if routing.RateLimitPerUser > 0 {
		allowed, err := p.rateLimiter.CheckUserLimit(ctx, userID.String(), routing.RateLimitPerUser)
		if err != nil || !allowed {
			return allowed, err
		}
	}
	if routing.RateLimitPerService > 0 {
		allowed, err := p.rateLimiter.CheckServiceLimit(ctx, envelope.SourceService, envelope.EventType, routing.RateLimitPerService)
		if err != nil || !allowed {
			return allowed, err
		}
	}
	return true, nil
}

// renderTemplatesSafe renders templates with proper error handling
func (p *EventProcessor) renderTemplatesSafe(routing *entities.EventRoutingConfig, payload map[string]interface{}) (title, message, shortMessage string, err error) {
	// Ensure payload has a "payload" field for template compatibility
	// Some templates expect .payload.* while others expect .*
	enhancedPayload := p.enhancePayloadForTemplates(payload)

	title, err = p.templateRenderer.Render(routing.TitleTemplate, enhancedPayload)
	if err != nil {
		return "", "", "", fmt.Errorf("failed to render title template: %w", err)
	}

	message, err = p.templateRenderer.Render(routing.MessageTemplate, enhancedPayload)
	if err != nil {
		return "", "", "", fmt.Errorf("failed to render message template: %w", err)
	}

	if routing.ShortMessageTemplate != nil && *routing.ShortMessageTemplate != "" {
		shortMessage, err = p.templateRenderer.Render(*routing.ShortMessageTemplate, enhancedPayload)
		if err != nil {
			// Short message is optional, log but don't fail
			logger.Warn("Failed to render short message template, using message as fallback", zap.Error(err))
			shortMessage = truncateString(message, 100)
		}
	} else {
		shortMessage = truncateString(message, 100)
	}

	return title, message, shortMessage, nil
}

// truncateString safely truncates strings containing UTF-8 characters
func truncateString(s string, maxRunes int) string {
	runes := []rune(s)
	if len(runes) > maxRunes {
		return string(runes[:maxRunes]) + "..."
	}
	return s
}

// enhancePayloadForTemplates ensures template compatibility
func (p *EventProcessor) enhancePayloadForTemplates(payload map[string]interface{}) map[string]interface{} {
	enhanced := make(map[string]interface{})

	// Copy all original fields
	for k, v := range payload {
		enhanced[k] = v
	}

	// If there's a nested "payload" field, also expose its fields at root level
	if nestedPayload, ok := payload["payload"].(map[string]interface{}); ok {
		for k, v := range nestedPayload {
			// Don't overwrite existing root-level fields
			if _, exists := enhanced[k]; !exists {
				enhanced[k] = v
			}
		}
	}
	return enhanced
}

func (p *EventProcessor) buildNotification(
	userID uuid.UUID,
	envelope *dto.EventEnvelope,
	routing *entities.EventRoutingConfig,
	title, message, shortMessage string,
	payload map[string]interface{},
) *entities.Notification {
	now := time.Now().UTC()
	evtID := envelope.EventID

	notification := &entities.Notification{
		ID:               uuid.New(),
		UserID:           userID,
		UserType:         envelope.GetUserType(),
		SourceService:    envelope.SourceService,
		EventType:        envelope.EventType,
		EventID:          &evtID,
		NotificationType: routing.NotificationType,
		Title:            title,
		Message:          message,
		ShortMessage:     &shortMessage,
		Priority:         routing.Priority,
		IsCritical:       routing.Priority == "urgent" || routing.Priority == "high",
		Metadata:         payload,
		CreatedAt:        now,
		Version:          1,
	}

	if routing.DefaultExpiresDays > 0 {
		expiresAt := now.AddDate(0, 0, routing.DefaultExpiresDays)
		notification.ExpiresAt = &expiresAt
	}

	if routing.DefaultAutoDeleteDays != nil && *routing.DefaultAutoDeleteDays > 0 {
		autoDeleteAt := now.AddDate(0, 0, *routing.DefaultAutoDeleteDays)
		notification.AutoDeleteAt = &autoDeleteAt
	}

	return notification
}

func (p *EventProcessor) addToRedisInbox(ctx context.Context, notification *entities.Notification) error {
	return p.redisInbox.AddToInbox(ctx, notification)
}

func (p *EventProcessor) incrementUnreadCounter(ctx context.Context, userID uuid.UUID) error {
	return p.redisInbox.IncrementUnreadCount(ctx, userID)
}

// buildOutboxMessage constructs the notification.created outbox message.
// Persistence is handled atomically with the notification via CreateWithOutbox.
func (p *EventProcessor) buildOutboxMessage(notification *entities.Notification, envelope *dto.EventEnvelope) (*entities.OutboxMessage, error) {
	var shortMsgStr string
	if notification.ShortMessage != nil {
		shortMsgStr = *notification.ShortMessage
	}

	wsData := map[string]interface{}{
		"id":               notification.ID.String(),
		"title":            notification.Title,
		"message":          notification.Message,
		"shortMessage":     shortMsgStr,
		"notificationType": notification.NotificationType,
		"priority":         notification.Priority,
		"createdAt":        notification.CreatedAt,
		"isRead":           false,
	}

	wsMessage := map[string]interface{}{
		"type":      "notification",
		"data":      wsData,
		"userId":    notification.UserID.String(),
		"timestamp": time.Now().UTC(),
	}

	payloadBytes, err := json.Marshal(wsMessage)
	if err != nil {
		return nil, fmt.Errorf("failed to marshal websocket message: %w", err)
	}

	return &entities.OutboxMessage{
		ID:                uuid.New(),
		EventType:         "notification.created",
		EventID:           envelope.EventID,
		RoutingKey:        "notification.created",
		Broker:            entities.OutboxBrokerAPI,
		Payload:           payloadBytes,
		Status:            entities.OutboxStatusPending,
		RetryCount:        0,
		MaxRetries:        3,
		DeliveryGuarantee: "at_least_once",
		CreatedAt:         time.Now().UTC(),
	}, nil
}

// createDeliveryRecords persists per-channel delivery lifecycle rows for the
// channels declared in the routing config. in_app is marked delivered
// immediately (the notification is already persisted and in the Redis inbox);
// external channels start pending for the delivery worker to attempt.
// Best-effort: failures are logged but never fail event processing.
func (p *EventProcessor) createDeliveryRecords(ctx context.Context, notification *entities.Notification, routing *entities.EventRoutingConfig, envelope *dto.EventEnvelope) {
	if p.deliveryTracker == nil {
		return
	}

	channels := routing.GetDeliveryChannels()
	if len(channels) == 0 {
		channels = []string{entities.DeliveryChannelInApp}
	}

	now := time.Now().UTC()
	deliveries := make([]entities.NotificationDeliveryStatus, 0, len(channels))
	for _, channel := range channels {
		d := entities.NotificationDeliveryStatus{
			NotificationID: notification.ID,
			UserID:         notification.UserID,
			Channel:        channel,
			Status:         entities.DeliveryStatusPending,
			RetryCount:     0,
			MaxRetries:     3,
			CreatedAt:      now,
		}
		if channel == entities.DeliveryChannelInApp {
			// In-app delivery is synchronous: persisted + Redis inbox + WS via outbox.
			d.Status = entities.DeliveryStatusDelivered
			d.DeliveredAt = &now
			d.UpdatedAt = &now
		}
		deliveries = append(deliveries, d)
	}

	if err := p.deliveryTracker.CreateBatch(ctx, deliveries); err != nil {
		logger.Warn("Failed to record delivery lifecycle rows (non-fatal)",
			zap.String("eventId", envelope.EventID),
			zap.String("notificationId", notification.ID.String()),
			zap.Error(err))
	}
}

// relayEvent relays the original event envelope to notification's outbox for other consumers.
// This makes notification-service the central event hub while preserving original event identity.
func (p *EventProcessor) relayEvent(ctx context.Context, envelope *dto.EventEnvelope) error {
	// Create relay metadata
	relayMetadata := map[string]interface{}{
		"relayedBy": "notification-service",
		"relayedAt": time.Now().UTC(),
		"originalEventId": envelope.EventID,
		"originalEventType": envelope.EventType,
		"originalSourceService": envelope.SourceService,
	}

	// Marshal the relay payload
	relayPayload, err := json.Marshal(map[string]interface{}{
		"eventId": envelope.EventID,
		"eventType": envelope.EventType,
		"sourceService": envelope.SourceService,
		"timestamp": envelope.Timestamp,
		"version": envelope.Version,
		"userId": envelope.UserID,
		"userType": envelope.UserType,
		"payload": envelope.Payload,
		"relay": relayMetadata,
	})
	if err != nil {
		return fmt.Errorf("failed to marshal relay payload: %w", err)
	}

	// Create outbox message for relay
	relayMsg := &entities.OutboxMessage{
		ID:                uuid.New(),
		EventType:         envelope.EventType,
		EventID:           envelope.EventID,
		RoutingKey:        envelope.EventType,
		Broker:            entities.OutboxBrokerAPI,
		Payload:           relayPayload,
		Status:            entities.OutboxStatusPending,
		RetryCount:        0,
		MaxRetries:        3,
		DeliveryGuarantee: "at_least_once",
		IsRelay:           true, // Mark as relayed event
		CreatedAt:         time.Now().UTC(),
	}

	return p.outboxRepo.Create(ctx, relayMsg)
}