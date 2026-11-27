// File: test/integration/event_processor_test.go
package integration

import (
	"context"
	"encoding/json"
	"testing"
	"time"

	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/dto"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/services"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/test/unit/testhelpers"
)

func TestEventProcessor_ProcessEvent_Success(t *testing.T) {
	// Setup mocks
	mockNotificationRepo := &testhelpers.MockNotificationRepository{
		CreateFunc: func(ctx context.Context, n *entities.Notification) error {
			if n.ID == uuid.Nil {
				t.Error("Notification ID should not be nil")
			}
			return nil
		},
	}

	mockRoutingRepo := &testhelpers.MockRoutingRepository{
		GetByServiceAndEventFunc: func(ctx context.Context, sourceService, eventType string) (*entities.EventRoutingConfig, error) {
			return &entities.EventRoutingConfig{
				ID:                    1,
				SourceService:         sourceService,
				EventType:             eventType,
				NotificationType:      "security_alert",
				Priority:              "normal",
				TitleTemplate:         "Test Title",
				MessageTemplate:       "Test Message",
				IsActive:              true,
				DefaultExpiresDays:    30,
				DefaultAutoDeleteDays: intPtr(90),
			}, nil
		},
	}

	mockPreferenceRepo := &testhelpers.MockPreferenceRepository{
		GetByUserIDFunc: func(ctx context.Context, userID uuid.UUID) (*entities.UserNotificationPreference, error) {
			return entities.DefaultPreferences(userID, "admin"), nil
		},
		IsServiceMutedFunc:          func(ctx context.Context, userID uuid.UUID, service string) (bool, error) { return false, nil },
		IsNotificationTypeMutedFunc: func(ctx context.Context, userID uuid.UUID, notifType string) (bool, error) { return false, nil },
		AreQuietHoursActiveFunc:     func(ctx context.Context, userID uuid.UUID) (bool, error) { return false, nil },
	}

	mockOutboxRepo := &testhelpers.MockOutboxRepository{
		CreateFunc: func(ctx context.Context, msg *entities.OutboxMessage) error { return nil },
	}

	templateRenderer := services.NewTemplateRenderer()
	rateLimiter := services.NewRateLimiter(nil)

	processor := services.NewEventProcessor(
		mockNotificationRepo,
		mockRoutingRepo,
		mockPreferenceRepo,
		mockOutboxRepo,
		nil, // redisClient
		templateRenderer,
	)
	processor.SetRateLimiter(rateLimiter)

	// Create test event
	userID := uuid.New().String()
	payload := map[string]interface{}{
		"clientIp":    "192.168.1.1",
		"loginMethod": "password",
		"loginTime":   time.Now().Format(time.RFC3339),
	}
	payloadBytes, _ := json.Marshal(payload)

	envelope := &dto.EventEnvelope{
		EventID:       uuid.New().String(),
		EventType:     "admin.loggedin",
		SourceService: "auth-service",
		Timestamp:     time.Now(),
		Version:       "1.0",
		UserID:        &userID,
		UserType:      stringPtr("admin"),
		Payload:       payloadBytes,
	}

	// Process event
	err := processor.ProcessEvent(context.Background(), envelope)
	if err != nil {
		t.Errorf("Expected no error, got %v", err)
	}
}

func TestEventProcessor_ProcessEvent_Duplicate(t *testing.T) {
	// Test idempotency - second call should be skipped
	// Implementation depends on Redis being available
	t.Skip("Requires Redis for idempotency testing")
}

func intPtr(i int) *int { return &i }
func stringPtr(s string) *string { return &s }