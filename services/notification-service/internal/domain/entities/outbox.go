// File: internal/domain/entities/outbox.go
package entities

import (
	"database/sql/driver"
	"encoding/json"
	"errors"
	"time"

	"github.com/google/uuid"
)

// Outbox status constants
const (
	OutboxStatusPending = "pending"
	OutboxStatusSent    = "sent"
	OutboxStatusFailed  = "failed"
)

// Outbox broker constants
const (
	OutboxBrokerAPI      = "api"
	OutboxBrokerKafka    = "kafka"
	OutboxBrokerRabbitMQ = "rabbitmq"
)

// JSONBStringMap defines standard custom value scanner formatting implementations for structural maps matching headers tracking schema constraints
type JSONBStringMap map[string]string

func (m JSONBStringMap) Value() (driver.Value, error) {
	if m == nil {
		return []byte("{}"), nil
	}
	return json.Marshal(m)
}

func (m *JSONBStringMap) Scan(value interface{}) error {
	if value == nil {
		*m = make(JSONBStringMap)
		return nil
	}
	bytes, ok := value.([]byte)
	if !ok {
		return errors.New("type assertion to []byte failed for JSONBStringMap")
	}
	return json.Unmarshal(bytes, m)
}

// OutboxMessage represents messages waiting to be sent to message brokers.
type OutboxMessage struct {
	ID                uuid.UUID       `json:"id" gorm:"column:id;type:uuid;primaryKey" db:"id"`
	EventType         string          `json:"event_type" gorm:"column:event_type;type:varchar(100);not null;index" db:"event_type"`
	EventID           string          `json:"event_id" gorm:"column:event_id;type:varchar(255);not null;uniqueIndex" db:"event_id"`
	CorrelationID     *string         `json:"correlation_id,omitempty" gorm:"column:correlation_id;type:varchar(255)" db:"correlation_id"`
	CausationID       *string         `json:"causation_id,omitempty" gorm:"column:causation_id;type:varchar(255)" db:"causation_id"`
	RoutingKey        string          `json:"routing_key" gorm:"column:routing_key;type:varchar(100);not null" db:"routing_key"`
	Broker            string          `json:"broker" gorm:"column:broker;type:varchar(50);not null" db:"broker"`
	Payload           json.RawMessage `json:"payload" gorm:"column:payload;type:jsonb;not null" db:"payload"`
	PayloadSizeBytes  *int            `json:"payload_size_bytes,omitempty" gorm:"column:payload_size_bytes" db:"payload_size_bytes"`
	Status            string          `json:"status" gorm:"column:status;type:varchar(50);not null;default:'pending'" db:"status"`
	ProcessedAt       *time.Time      `json:"processed_at,omitempty" gorm:"column:processed_at;type:timestamp with time zone" db:"processed_at"`
	PublishedAt       *time.Time      `json:"published_at,omitempty" gorm:"column:published_at;type:timestamp with time zone" db:"published_at"`
	RetryCount        int16           `json:"retry_count" gorm:"column:retry_count;type:smallint;not null;default:0" db:"retry_count"`
	MaxRetries        int16           `json:"max_retries" gorm:"column:max_retries;type:smallint;not null;default:3" db:"max_retries"`
	NextRetryAt       *time.Time      `json:"next_retry_at,omitempty" gorm:"column:next_retry_at;type:timestamp with time zone" db:"next_retry_at"`
	LastError         *string         `json:"last_error,omitempty" gorm:"column:last_error;type:text" db:"last_error"`
	ErrorDetails      json.RawMessage `json:"error_details,omitempty" gorm:"column:error_details;type:jsonb" db:"error_details"`
	PartitionKey      *string         `json:"partition_key,omitempty" gorm:"column:partition_key;type:varchar(255)" db:"partition_key"`
	Headers           JSONBStringMap  `json:"headers" gorm:"column:headers;type:jsonb;not null;default:'{}'" db:"headers"`
	DeliveryGuarantee string          `json:"delivery_guarantee" gorm:"column:delivery_guarantee;type:varchar(20);not null;default:'at_least_once'" db:"delivery_guarantee"`
	IsRelay           bool            `json:"is_relay" gorm:"column:is_relay;type:boolean;not null;default:false" db:"is_relay"`
	CreatedAt         time.Time       `json:"created_at" gorm:"column:created_at;type:timestamp with time zone;not null;index" db:"created_at"`
	UpdatedAt         *time.Time      `json:"updated_at,omitempty" gorm:"column:updated_at;type:timestamp with time zone" db:"updated_at"`
}

// TableName returns the exact PostgreSQL table name.
func (OutboxMessage) TableName() string {
	return "outbox_messages"
}

func (o *OutboxMessage) IsPending() bool {
	return o.Status == OutboxStatusPending
}

func (o *OutboxMessage) IsFailed() bool {
	return o.Status == OutboxStatusFailed
}

func (o *OutboxMessage) MarkAsSent() {
	now := time.Now().UTC()
	o.Status = OutboxStatusSent
	o.PublishedAt = &now
	o.ProcessedAt = &now
	o.UpdatedAt = &now
}

func (o *OutboxMessage) MarkAsFailed(err error) {
	now := time.Now().UTC()
	o.Status = OutboxStatusFailed
	errMsg := err.Error()
	o.LastError = &errMsg
	o.UpdatedAt = &now
}

func (o *OutboxMessage) ShouldRetry() bool {
	return (o.Status == OutboxStatusPending || o.Status == OutboxStatusFailed) && o.RetryCount < o.MaxRetries
}

func (o *OutboxMessage) IncrementRetry() {
	o.RetryCount++
	backoffSeconds := 1 << uint(o.RetryCount)
	nextRetry := time.Now().UTC().Add(time.Duration(backoffSeconds) * time.Second)
	o.NextRetryAt = &nextRetry

	now := time.Now().UTC()
	o.UpdatedAt = &now
}