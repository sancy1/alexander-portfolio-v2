// File: internal/domain/entities/event.go
// Purpose: Domain entity for storing raw events from all services
// Layer: Domain Entities

package entities

import (
	"time"

	"github.com/google/uuid"
)

// Event represents a raw event received from any service
type Event struct {
	ID            uuid.UUID       `json:"id" db:"id"`
	EventID       uuid.UUID       `json:"eventId" db:"event_id"` // Original event ID from source service
	EventType     string          `json:"eventType" db:"event_type"`
	SourceService string          `json:"sourceService" db:"source_service"`
	UserID        *uuid.UUID      `json:"userId,omitempty" db:"user_id"`
	UserType      *string         `json:"userType,omitempty" db:"user_type"`
	Payload       []byte          `json:"payload" db:"payload"` // JSON payload
	Metadata      map[string]interface{} `json:"metadata,omitempty" db:"metadata"`
	ProcessedAt   *time.Time      `json:"processedAt,omitempty" db:"processed_at"`
	CreatedAt     time.Time       `json:"createdAt" db:"created_at"`
}

// NewEvent creates a new Event entity
func NewEvent(eventID uuid.UUID, eventType, sourceService string, userID *uuid.UUID, userType *string, payload []byte) *Event {
	return &Event{
		ID:            uuid.New(),
		EventID:       eventID,
		EventType:     eventType,
		SourceService: sourceService,
		UserID:        userID,
		UserType:      userType,
		Payload:       payload,
		CreatedAt:     time.Now(),
	}
}

// MarkAsProcessed marks the event as processed
func (e *Event) MarkAsProcessed() {
	now := time.Now()
	e.ProcessedAt = &now
}

// IsProcessed returns true if the event has been processed
func (e *Event) IsProcessed() bool {
	return e.ProcessedAt != nil
}
