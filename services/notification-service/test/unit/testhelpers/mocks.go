// File: test/testhelpers/mocks.go
package testhelpers

import (
	"context"
	"time"

	"github.com/google/uuid"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/dto"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/domain/entities"
)

// MockNotificationRepository implements NotificationRepositoryInterface for testing
type MockNotificationRepository struct {
	CreateFunc         func(ctx context.Context, n *entities.Notification) error
	CreateWithOutboxFunc func(ctx context.Context, n *entities.Notification, msg *entities.OutboxMessage) error
	UpdateFunc         func(ctx context.Context, n *entities.Notification) error
	GetByIDFunc        func(ctx context.Context, id, userID uuid.UUID) (*entities.Notification, error)
	GetByUserIDFunc    func(ctx context.Context, userID uuid.UUID, limit, offset int) ([]entities.Notification, int64, error)
	GetUnreadCountFunc func(ctx context.Context, userID uuid.UUID) (int64, error)
	MarkAsReadFunc     func(ctx context.Context, id, userID uuid.UUID) error
	MarkAsUnreadFunc   func(ctx context.Context, id, userID uuid.UUID) error
	ArchiveFunc        func(ctx context.Context, id, userID uuid.UUID) error
	SoftDeleteFunc     func(ctx context.Context, id, userID uuid.UUID) error
}

func (m *MockNotificationRepository) Create(ctx context.Context, n *entities.Notification) error {
	if m.CreateFunc != nil {
		return m.CreateFunc(ctx, n)
	}
	return nil
}

func (m *MockNotificationRepository) CreateWithOutbox(ctx context.Context, n *entities.Notification, msg *entities.OutboxMessage) error {
	if m.CreateWithOutboxFunc != nil {
		return m.CreateWithOutboxFunc(ctx, n, msg)
	}
	// Default: preserve legacy CreateFunc behavior so existing tests still observe the notification write.
	return m.Create(ctx, n)
}

func (m *MockNotificationRepository) Update(ctx context.Context, n *entities.Notification) error {
	if m.UpdateFunc != nil {
		return m.UpdateFunc(ctx, n)
	}
	return nil
}

func (m *MockNotificationRepository) GetByID(ctx context.Context, id, userID uuid.UUID) (*entities.Notification, error) {
	if m.GetByIDFunc != nil {
		return m.GetByIDFunc(ctx, id, userID)
	}
	return nil, nil
}

func (m *MockNotificationRepository) GetByUserID(ctx context.Context, userID uuid.UUID, limit, offset int) ([]entities.Notification, int64, error) {
	if m.GetByUserIDFunc != nil {
		return m.GetByUserIDFunc(ctx, userID, limit, offset)
	}
	return nil, 0, nil
}

func (m *MockNotificationRepository) GetUnreadCount(ctx context.Context, userID uuid.UUID) (int64, error) {
	if m.GetUnreadCountFunc != nil {
		return m.GetUnreadCountFunc(ctx, userID)
	}
	return 0, nil
}

func (m *MockNotificationRepository) MarkAsRead(ctx context.Context, id, userID uuid.UUID) error {
	if m.MarkAsReadFunc != nil {
		return m.MarkAsReadFunc(ctx, id, userID)
	}
	return nil
}

func (m *MockNotificationRepository) MarkAsUnread(ctx context.Context, id, userID uuid.UUID) error {
	if m.MarkAsUnreadFunc != nil {
		return m.MarkAsUnreadFunc(ctx, id, userID)
	}
	return nil
}

func (m *MockNotificationRepository) Archive(ctx context.Context, id, userID uuid.UUID) error {
	if m.ArchiveFunc != nil {
		return m.ArchiveFunc(ctx, id, userID)
	}
	return nil
}

func (m *MockNotificationRepository) SoftDelete(ctx context.Context, id, userID uuid.UUID) error {
	if m.SoftDeleteFunc != nil {
		return m.SoftDeleteFunc(ctx, id, userID)
	}
	return nil
}

// MockRoutingRepository stub pattern
type MockRoutingRepository struct {
	GetByServiceAndEventFunc func(ctx context.Context, sourceService, eventType string) (*entities.EventRoutingConfig, error)
	GetAllActiveFunc         func(ctx context.Context) ([]entities.EventRoutingConfig, error)
}

func (m *MockRoutingRepository) GetByServiceAndEvent(ctx context.Context, src, ev string) (*entities.EventRoutingConfig, error) {
	if m.GetByServiceAndEventFunc != nil {
		return m.GetByServiceAndEventFunc(ctx, src, ev)
	}
	return nil, nil
}

func (m *MockRoutingRepository) GetAllActive(ctx context.Context) ([]entities.EventRoutingConfig, error) {
	if m.GetAllActiveFunc != nil {
		return m.GetAllActiveFunc(ctx)
	}
	return nil, nil
}

// MockPreferenceRepository stub pattern
type MockPreferenceRepository struct {
	GetByUserIDFunc             func(ctx context.Context, userID uuid.UUID) (*entities.UserNotificationPreference, error)
	IsServiceMutedFunc          func(ctx context.Context, userID uuid.UUID, service string) (bool, error)
	IsNotificationTypeMutedFunc func(ctx context.Context, userID uuid.UUID, notifType string) (bool, error)
	AreQuietHoursActiveFunc     func(ctx context.Context, userID uuid.UUID) (bool, error)
	UpsertFunc                  func(ctx context.Context, pref *entities.UserNotificationPreference) error
}

func (m *MockPreferenceRepository) GetByUserID(ctx context.Context, uid uuid.UUID) (*entities.UserNotificationPreference, error) {
	if m.GetByUserIDFunc != nil {
		return m.GetByUserIDFunc(ctx, uid)
	}
	return nil, nil
}

func (m *MockPreferenceRepository) IsServiceMuted(ctx context.Context, uid uuid.UUID, srv string) (bool, error) {
	if m.IsServiceMutedFunc != nil {
		return m.IsServiceMutedFunc(ctx, uid, srv)
	}
	return false, nil
}

func (m *MockPreferenceRepository) IsNotificationTypeMuted(ctx context.Context, uid uuid.UUID, nt string) (bool, error) {
	if m.IsNotificationTypeMutedFunc != nil {
		return m.IsNotificationTypeMutedFunc(ctx, uid, nt)
	}
	return false, nil
}

func (m *MockPreferenceRepository) AreQuietHoursActive(ctx context.Context, uid uuid.UUID) (bool, error) {
	if m.AreQuietHoursActiveFunc != nil {
		return m.AreQuietHoursActiveFunc(ctx, uid)
	}
	return false, nil
}

func (m *MockPreferenceRepository) Upsert(ctx context.Context, pref *entities.UserNotificationPreference) error {
	if m.UpsertFunc != nil {
		return m.UpsertFunc(ctx, pref)
	}
	return nil
}

// MockOutboxRepository stub pattern
type MockOutboxRepository struct {
	CreateFunc       func(ctx context.Context, msg *entities.OutboxMessage) error
	GetPendingFunc   func(ctx context.Context) ([]entities.OutboxMessage, error)
	GetByEventIDFunc func(ctx context.Context, eventID string) (*entities.OutboxMessage, error)
}

func (m *MockOutboxRepository) Create(ctx context.Context, msg *entities.OutboxMessage) error {
	if m.CreateFunc != nil {
		return m.CreateFunc(ctx, msg)
	}
	return nil
}

func (m *MockOutboxRepository) GetPending(ctx context.Context) ([]entities.OutboxMessage, error) {
	if m.GetPendingFunc != nil {
		return m.GetPendingFunc(ctx)
	}
	return nil, nil
}

func (m *MockOutboxRepository) GetByEventID(ctx context.Context, eventID string) (*entities.OutboxMessage, error) {
	if m.GetByEventIDFunc != nil {
		return m.GetByEventIDFunc(ctx, eventID)
	}
	return nil, nil
}

// MockEventEnvelope creates a test event envelope for processing
func MockEventEnvelope(eventType, sourceService, userID string) *dto.EventEnvelope {
	uid := userID
	payload := []byte(`{"test": "data"}`)

	return &dto.EventEnvelope{
		EventID:       uuid.New().String(),
		EventType:     eventType,
		SourceService: sourceService,
		Timestamp:     time.Now(),
		Version:       "1.0",
		UserID:        &uid,
		UserType:      stringPtr("admin"),
		Payload:       payload,
	}
}

func stringPtr(s string) *string {
	return &s
}