// File: internal/domain/entities/delivery.go
package entities

import (
	"encoding/json"
	"time"
	"github.com/google/uuid"
)

// Channel constants
const (
	DeliveryChannelInApp   = "in_app"
	DeliveryChannelEmail   = "email"
	DeliveryChannelPush    = "push"
	DeliveryChannelSMS     = "sms"
	DeliveryChannelWebhook = "webhook"
)

// Status constants
const (
	DeliveryStatusPending   = "pending"
	DeliveryStatusSent      = "sent"
	DeliveryStatusDelivered = "delivered"
	DeliveryStatusFailed    = "failed"
)

// NotificationDeliveryStatus tracks delivery attempts for each individual channel.
type NotificationDeliveryStatus struct {
	ID                int64           `json:"id" gorm:"column:id;primaryKey"`
	NotificationID    uuid.UUID       `json:"notification_id" gorm:"column:notification_id;type:uuid;not null;index" db:"notification_id"`
	UserID            uuid.UUID       `json:"user_id" gorm:"column:user_id;type:uuid;not null;index" db:"user_id"`
	Channel           string          `json:"channel" gorm:"column:channel;type:varchar(50);not null" db:"channel"`
	Status            string          `json:"status" gorm:"column:status;type:varchar(50);not null;default:'pending'" db:"status"`
	StatusMessage     *string         `json:"status_message,omitempty" gorm:"column:status_message;type:text" db:"status_message"`
	RetryCount        int16           `json:"retry_count" gorm:"column:retry_count;type:smallint;not null;default:0" db:"retry_count"`
	MaxRetries        int16           `json:"max_retries" gorm:"column:max_retries;type:smallint;not null;default:3" db:"max_retries"`
	NextRetryAt       *time.Time      `json:"next_retry_at,omitempty" gorm:"column:next_retry_at" db:"next_retry_at"`
	ProviderReference *string         `json:"provider_reference,omitempty" gorm:"column:provider_reference;type:varchar(500)" db:"provider_reference"`
	ProviderResponse  json.RawMessage `json:"provider_response,omitempty" gorm:"column:provider_response;serializer:json;type:jsonb" db:"provider_response"`
	IPAddress         *string         `json:"ip_address,omitempty" gorm:"column:ip_address;type:inet" db:"ip_address"`
	UserAgent         *string         `json:"user_agent,omitempty" gorm:"column:user_agent;type:text" db:"user_agent"`
	DeviceID          *string         `json:"device_id,omitempty" gorm:"column:device_id;type:varchar(255)" db:"device_id"`
	CreatedAt         time.Time       `json:"created_at" gorm:"column:created_at;not null" db:"created_at"`
	UpdatedAt         *time.Time      `json:"updated_at,omitempty" gorm:"column:updated_at" db:"updated_at"`
	SentAt            *time.Time      `json:"sent_at,omitempty" gorm:"column:sent_at" db:"sent_at"`
	DeliveredAt       *time.Time      `json:"delivered_at,omitempty" gorm:"column:delivered_at" db:"delivered_at"`
	FailedAt          *time.Time      `json:"failed_at,omitempty" gorm:"column:failed_at" db:"failed_at"`
}

// TableName returns the exact PostgreSQL table name.
func (NotificationDeliveryStatus) TableName() string {
	return "notification_delivery_status"
}

// Mutation tracking state helpers
func (d *NotificationDeliveryStatus) MarkAsSent() {
	now := time.Now().UTC()
	d.Status = DeliveryStatusSent
	d.SentAt = &now
	d.UpdatedAt = &now
}

func (d *NotificationDeliveryStatus) MarkAsDelivered() {
	now := time.Now().UTC()
	d.Status = DeliveryStatusDelivered
	d.DeliveredAt = &now
	d.UpdatedAt = &now
}

func (d *NotificationDeliveryStatus) MarkAsFailed(errMsg string) {
	now := time.Now().UTC()
	d.Status = DeliveryStatusFailed
	d.FailedAt = &now
	d.StatusMessage = &errMsg
	d.UpdatedAt = &now
}

func (d *NotificationDeliveryStatus) ShouldRetry() bool {
	return (d.Status == DeliveryStatusPending || d.Status == DeliveryStatusFailed) && d.RetryCount < d.MaxRetries
}

func (d *NotificationDeliveryStatus) IncrementRetry() {
	d.RetryCount++
	// Exponential backoff duration calculation
	backoffSeconds := 1 << uint(d.RetryCount)
	nextRetry := time.Now().UTC().Add(time.Duration(backoffSeconds) * time.Second)
	d.NextRetryAt = &nextRetry
	
	now := time.Now().UTC()
	d.UpdatedAt = &now
}