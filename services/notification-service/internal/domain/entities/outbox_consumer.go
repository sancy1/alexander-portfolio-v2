// File: internal/domain/entities/outbox_consumer.go
package entities

import (
	"time"

	"github.com/google/uuid"
)

// OutboxMessageConsumer tracks per-consumer processed state for outbox messages.
// This enables fan-out to multiple consumers, each with their own processed state.
type OutboxMessageConsumer struct {
	OutboxMessageID uuid.UUID  `json:"outbox_message_id" gorm:"column:outbox_message_id;type:uuid;not null;primaryKey" db:"outbox_message_id"`
	ConsumerID      string     `json:"consumer_id" gorm:"column:consumer_id;type:varchar(50);not null;primaryKey" db:"consumer_id"`
	ProcessedAt     *time.Time `json:"processed_at,omitempty" gorm:"column:processed_at;type:timestamptz" db:"processed_at"`
	Error           *string    `json:"error,omitempty" gorm:"column:error;type:text" db:"error"`
	CreatedAt       time.Time  `json:"created_at" gorm:"column:created_at;type:timestamptz;not null;default:CURRENT_TIMESTAMP" db:"created_at"`
}

// TableName returns the exact PostgreSQL table name.
func (OutboxMessageConsumer) TableName() string {
	return "outbox_message_consumers"
}

// IsProcessed returns true if this consumer has processed the message.
func (c *OutboxMessageConsumer) IsProcessed() bool {
	return c.ProcessedAt != nil
}

// MarkAsProcessed marks this consumer as having processed the message.
func (c *OutboxMessageConsumer) MarkAsProcessed() {
	now := time.Now().UTC()
	c.ProcessedAt = &now
}

// MarkAsFailed marks this consumer as having failed to process the message.
func (c *OutboxMessageConsumer) MarkAsFailed(err error) {
	if err != nil {
		errStr := err.Error()
		c.Error = &errStr
	}
}

// ClearError clears any previous error.
func (c *OutboxMessageConsumer) ClearError() {
	c.Error = nil
}
