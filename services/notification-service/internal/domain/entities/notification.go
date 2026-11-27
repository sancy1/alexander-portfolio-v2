// File: internal/domain/entities/notification.go
package entities

import (
	"database/sql/driver"
	"encoding/json"
	"errors"
	"time"

	"github.com/google/uuid"
)

// Priority constants
const (
	PriorityLow    = "low"
	PriorityNormal = "normal"
	PriorityHigh   = "high"
	PriorityUrgent = "urgent"
)

// User context categorization
const (
	UserTypeAdmin      = "admin"
	UserTypeSocialUser = "social-user"
	UserTypeBlogAuthor = "blog-author"
	UserTypeSystem     = "system"
)

// JSONBMap definitions allow transparent cross-library scanning/valuing behavior for jsonb database formats
type JSONBMap map[string]interface{}

func (j JSONBMap) Value() (driver.Value, error) {
	if j == nil {
		return []byte("{}"), nil
	}
	return json.Marshal(j)
}

func (j *JSONBMap) Scan(value interface{}) error {
	if value == nil {
		*j = make(JSONBMap)
		return nil
	}
	bytes, ok := value.([]byte)
	if !ok {
		return errors.New("type assertion to []byte failed")
	}
	return json.Unmarshal(bytes, j)
}

// Notification represents the primary entity model for storage engines.
type Notification struct {
	ID               uuid.UUID `json:"id" gorm:"column:id;type:uuid;primaryKey" db:"id"`
	UserID           uuid.UUID `json:"user_id" gorm:"column:user_id;type:uuid;not null;index" db:"user_id"`
	UserType         string    `json:"user_type" gorm:"column:user_type;type:varchar(50);not null" db:"user_type"`
	SourceService    string    `json:"source_service" gorm:"column:source_service;type:varchar(100);not null;index" db:"source_service"`
	EventType        string    `json:"event_type" gorm:"column:event_type;type:varchar(200);not null;index" db:"event_type"`
	EventID          *string   `json:"event_id,omitempty" gorm:"column:event_id;type:varchar(255);index" db:"event_id"`
	NotificationType string    `json:"notification_type" gorm:"column:notification_type;type:varchar(100);not null" db:"notification_type"`

	// Content fields
	Title        string  `json:"title" gorm:"column:title;type:varchar(500);not null" db:"title"`
	Message      string  `json:"message" gorm:"column:message;type:text;not null" db:"message"`
	ShortMessage *string `json:"short_message,omitempty" gorm:"column:short_message;type:varchar(255)" db:"short_message"`

	// Priority & criticality
	Priority   string `json:"priority" gorm:"column:priority;type:varchar(20);default:'normal'" db:"priority"`
	IsCritical bool   `json:"is_critical" gorm:"column:is_critical;default:false;not null" db:"is_critical"`

	// JSONB flexible data
	Metadata JSONBMap `json:"metadata" gorm:"column:metadata;type:jsonb;default:'{}'" db:"metadata"`
	Actions  JSONBMap `json:"actions,omitempty" gorm:"column:actions;type:jsonb;default:'{}'" db:"actions"`

	// Status flags
	IsRead      bool `json:"is_read" gorm:"column:is_read;default:false;not null" db:"is_read"`
	IsArchived  bool `json:"is_archived" gorm:"column:is_archived;default:false;not null" db:"is_archived"`
	IsDeleted   bool `json:"is_deleted" gorm:"column:is_deleted;default:false;not null" db:"is_deleted"`
	IsDismissed bool `json:"is_dismissed" gorm:"column:is_dismissed;default:false;not null" db:"is_dismissed"`
	IsFlagged   bool `json:"is_flagged" gorm:"column:is_flagged;default:false;not null" db:"is_flagged"`
	IsPinned    bool `json:"is_pinned" gorm:"column:is_pinned;default:false;not null" db:"is_pinned"`

	// Timestamps
	CreatedAt   time.Time  `json:"created_at" gorm:"column:created_at;type:timestamp with time zone;not null;index" db:"created_at"`
	UpdatedAt   *time.Time `json:"updated_at,omitempty" gorm:"column:updated_at;type:timestamp with time zone;index" db:"updated_at"`
	DeliveredAt *time.Time `json:"delivered_at,omitempty" gorm:"column:delivered_at;type:timestamp with time zone;index" db:"delivered_at"`
	SeenAt      *time.Time `json:"seen_at,omitempty" gorm:"column:seen_at;type:timestamp with time zone;index" db:"seen_at"`
	ReadAt      *time.Time `json:"read_at,omitempty" gorm:"column:read_at;type:timestamp with time zone;index" db:"read_at"`
	DismissedAt *time.Time `json:"dismissed_at,omitempty" gorm:"column:dismissed_at;type:timestamp with time zone;index" db:"dismissed_at"`
	ArchivedAt  *time.Time `json:"archived_at,omitempty" gorm:"column:archived_at;type:timestamp with time zone;index" db:"archived_at"`
	DeletedAt   *time.Time `json:"deleted_at,omitempty" gorm:"column:deleted_at;type:timestamp with time zone;index" db:"deleted_at"`
	FlaggedAt   *time.Time `json:"flagged_at,omitempty" gorm:"column:flagged_at;type:timestamp with time zone;index" db:"flagged_at"`
	PinnedAt    *time.Time `json:"pinned_at,omitempty" gorm:"column:pinned_at;type:timestamp with time zone;index" db:"pinned_at"`

	// Expiration & cleanup
	ExpiresAt    *time.Time `json:"expires_at,omitempty" gorm:"column:expires_at;type:timestamp with time zone;index" db:"expires_at"`
	AutoDeleteAt *time.Time `json:"auto_delete_at,omitempty" gorm:"column:auto_delete_at;type:timestamp with time zone;index" db:"auto_delete_at"`

	// Grouping & references
	GroupKey      *string    `json:"group_key,omitempty" gorm:"column:group_key;type:varchar(255);index" db:"group_key"`
	BatchID       *uuid.UUID `json:"batch_id,omitempty" gorm:"column:batch_id;type:uuid;index" db:"batch_id"`
	ReferenceID   *string    `json:"reference_id,omitempty" gorm:"column:reference_id;type:varchar(255);index" db:"reference_id"`
	ReferenceType *string    `json:"reference_type,omitempty" gorm:"column:reference_type;type:varchar(100);index" db:"reference_type"`

	// Auditing & versioning
	CreatedBy    *string `json:"created_by,omitempty" gorm:"column:created_by;type:varchar(255)" db:"created_by"`
	Version      int     `json:"version" gorm:"column:version;not null;default:1" db:"version"`
	SearchVector string  `json:"-" gorm:"column:search_vector;type:tsvector" db:"search_vector"`
}

// TableName returns the exact PostgreSQL table name.
func (Notification) TableName() string {
	return "notifications"
}

// IsValidPriority validates the priority value.
func (n *Notification) IsValidPriority() bool {
	switch n.Priority {
	case PriorityLow, PriorityNormal, PriorityHigh, PriorityUrgent:
		return true
	}
	return false
}

func (n *Notification) MarkAsRead() {
	now := time.Now().UTC()
	n.IsRead = true
	n.ReadAt = &now
	n.UpdatedAt = &now
}

func (n *Notification) MarkAsUnread() {
	now := time.Now().UTC()
	n.IsRead = false
	n.ReadAt = nil
	n.UpdatedAt = &now
}

func (n *Notification) Archive() {
	now := time.Now().UTC()
	n.IsArchived = true
	n.ArchivedAt = &now
	n.UpdatedAt = &now
}

func (n *Notification) RestoreFromArchive() {
	now := time.Now().UTC()
	n.IsArchived = false
	n.ArchivedAt = nil
	n.UpdatedAt = &now
}

func (n *Notification) SoftDelete() {
	now := time.Now().UTC()
	n.IsDeleted = true
	n.DeletedAt = &now
	n.UpdatedAt = &now
}

func (n *Notification) Dismiss() {
	now := time.Now().UTC()
	n.IsDismissed = true
	n.DismissedAt = &now
	n.UpdatedAt = &now
}

func (n *Notification) Flag() {
	now := time.Now().UTC()
	n.IsFlagged = true
	n.FlaggedAt = &now
	n.UpdatedAt = &now
}

func (n *Notification) Unflag() {
	now := time.Now().UTC()
	n.IsFlagged = false
	n.FlaggedAt = nil
	n.UpdatedAt = &now
}

func (n *Notification) Pin() {
	now := time.Now().UTC()
	n.IsPinned = true
	n.PinnedAt = &now
	n.UpdatedAt = &now
}

func (n *Notification) Unpin() {
	now := time.Now().UTC()
	n.IsPinned = false
	n.PinnedAt = nil
	n.UpdatedAt = &now
}

func (n *Notification) MarkAsDelivered() {
	now := time.Now().UTC()
	n.DeliveredAt = &now
	n.UpdatedAt = &now
}

func (n *Notification) MarkAsSeen() {
	now := time.Now().UTC()
	n.SeenAt = &now
	n.UpdatedAt = &now
}