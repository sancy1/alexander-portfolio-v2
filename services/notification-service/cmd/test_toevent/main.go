package main

import (
	"fmt"
	"log"

	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/dto"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/application/workers"
)

func main() {
	// Create a test message
	msg := &dto.GenericOutboxMessageDto{
		ID:          "test-event-id",
		EventType:   "test.event",
		RoutingKey:  "test.routing",
		Payload:     `{"userId": "11adabcd-664f-4c08-94f2-400b603d4bef", "message": "test"}`,
		CreatedAt:   "2026-11-25T10:00:00Z",
		ProcessedAt: nil,
	}

	// Create a test ingestor
	ingestor := &workers.GenericOutboxIngestorService{}

	// Call toEventEntity
	event := ingestor.ToEventEntityForTest(msg)
	
	if event == nil {
		log.Fatal("toEventEntity returned nil")
	}

	fmt.Printf("Event created successfully:\n")
	fmt.Printf("  ID: %s\n", event.ID)
	fmt.Printf("  EventID: %s\n", event.EventID)
	fmt.Printf("  EventType: %s\n", event.EventType)
	fmt.Printf("  SourceService: %s\n", event.SourceService)
	fmt.Printf("  UserID: %v\n", event.UserID)
	fmt.Printf("  Payload: %s\n", string(event.Payload))
}
