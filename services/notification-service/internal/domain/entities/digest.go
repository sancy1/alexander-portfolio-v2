// File: internal/domain/entities/digest.go
package entities

import (
	"encoding/json"
	"time"
	"github.com/google/uuid"
)

// Digest frequency constants
const (
	DigestFrequencyHourly = "hourly"
	DigestFrequencyDaily  = "daily"
	DigestFrequencyWeekly = "weekly"
)

// Digest status constants
const (
	DigestStatusPending   = "pending"
	DigestStatusDelivered = "delivered"
	DigestStatusRead      = "read"
)

// NotificationDigest represents aggregated notifications sent as a systematic cron batch.
type NotificationDigest struct {
	ID                  uuid.UUID       `json:"id" gorm:"column:id;type:uuid;primaryKey" db:"id"`
	UserID              uuid.UUID       `json:"user_id" gorm:"column:user_id;type:uuid;not null;index" db:"user_id"`
	UserType            string          `json:"user_type" gorm:"column:user_type;type:varchar(50);not null" db:"user_type"`
	DigestFrequency     string          `json:"digest_frequency" gorm:"column:digest_frequency;type:varchar(20);not null" db:"digest_frequency"`
	DigestPeriodStart   time.Time       `json:"digest_period_start" gorm:"column:digest_period_start;type:timestamptz;not null" db:"digest_period_start"`
	DigestPeriodEnd     time.Time       `json:"digest_period_end" gorm:"column:digest_period_end;type:timestamptz;not null" db:"digest_period_end"`
	NotificationIDs     []uuid.UUID     `json:"notification_ids" gorm:"column:notification_ids;type:uuid[];not null" db:"notification_ids"`
	Summary             json.RawMessage `json:"summary" gorm:"column:summary;type:jsonb;not null" db:"summary"`
	TotalCount          int             `json:"total_count" gorm:"column:total_count;not null;default:0" db:"total_count"`
	UnreadCount         int             `json:"unread_count" gorm:"column:unread_count;not null;default:0" db:"unread_count"`
	UrgentCount         int             `json:"urgent_count" gorm:"column:urgent_count;not null;default:0" db:"urgent_count"`
	HighPriorityCount   int             `json:"high_priority_count" gorm:"column:high_priority_count;not null;default:0" db:"high_priority_count"`
	NormalPriorityCount int             `json:"normal_priority_count" gorm:"column:normal_priority_count;not null;default:0" db:"normal_priority_count"`
	LowPriorityCount    int             `json:"low_priority_count" gorm:"column:low_priority_count;not null;default:0" db:"low_priority_count"`
	ServicesBreakdown   json.RawMessage `json:"services_breakdown" gorm:"column:services_breakdown;type:jsonb;not null;default:'{}'" db:"services_breakdown"`
	Status              string          `json:"status" gorm:"column:status;type:varchar(50);not null;default:'pending'" db:"status"`
	CreatedAt           time.Time       `json:"created_at" gorm:"column:created_at;not null" db:"created_at"`
	DeliveredAt         *time.Time      `json:"delivered_at,omitempty" gorm:"column:delivered_at" db:"delivered_at"`
	ReadAt              *time.Time      `json:"read_at,omitempty" gorm:"column:read_at" db:"read_at"`
}

// TableName returns the exact PostgreSQL table name.
func (NotificationDigest) TableName() string {
	return "notification_digests"
}

func (d *NotificationDigest) MarkAsDelivered() {
	now := time.Now().UTC()
	d.Status = DigestStatusDelivered
	d.DeliveredAt = &now
}

func (d *NotificationDigest) MarkAsRead() {
	now := time.Now().UTC()
	d.Status = DigestStatusRead
	d.ReadAt = &now
}