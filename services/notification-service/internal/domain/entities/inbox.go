// File: internal/domain/entities/inbox.go
package entities

import (
	"encoding/json"
	"time"

	"github.com/google/uuid"
)

// InboxMessage represents messages received from authservice (for idempotency)
type InboxMessage struct {
	ID         uuid.UUID       `json:"id" gorm:"column:id;type:uuid;primaryKey" db:"id"`
	EventID    uuid.UUID       `json:"event_id" gorm:"column:event_id;type:uuid;not null;uniqueIndex" db:"event_id"`
	EventType  string          `json:"event_type" gorm:"column:event_type;type:varchar(100);not null;index" db:"event_type"`
	RoutingKey string          `json:"routing_key" gorm:"column:routing_key;type:varchar(100);not null" db:"routing_key"`
	Payload    json.RawMessage `json:"payload" gorm:"column:payload;type:jsonb;not null" db:"payload"`
	ReceivedAt time.Time       `json:"received_at" gorm:"column:received_at;type:timestamp with time zone;not null" db:"received_at"`
	Processed  bool            `json:"processed" gorm:"column:processed;type:boolean;not null;default:false" db:"processed"`
	CreatedAt  time.Time       `json:"created_at" gorm:"column:created_at;type:timestamp with time zone;not null" db:"created_at"`
}

// TableName returns the exact PostgreSQL table name.
func (InboxMessage) TableName() string {
	return "inbox_messages"
}
