package workers

import (
	"testing"
	"time"

	"github.com/google/uuid"
)

func TestToEventEntity(t *testing.T) {
	// Create a test message
	msg := &GenericOutboxMessageDto{
		ID:         uuid.New(),
		EventType:  "test.event",
		RoutingKey: "test.routing",
		Payload:    `{"userId": "11adabcd-664f-4c08-94f2-400b603d4bef", "message": "test"}`,
		CreatedAt:  time.Now(),
	}

	// Create a test ingestor
	ingestor := &GenericOutboxIngestorService{
		serviceConfig: ServiceConfig{
			Name: "test-service",
		},
	}

	// Call toEventEntity
	event := ingestor.toEventEntity(msg)
	
	if event == nil {
		t.Fatal("toEventEntity returned nil")
	}

	t.Logf("Event created successfully:")
	t.Logf("  ID: %s", event.ID)
	t.Logf("  EventID: %s", event.EventID)
	t.Logf("  EventType: %s", event.EventType)
	t.Logf("  SourceService: %s", event.SourceService)
	t.Logf("  UserID: %v", event.UserID)
	t.Logf("  Payload: %s", string(event.Payload))
}
