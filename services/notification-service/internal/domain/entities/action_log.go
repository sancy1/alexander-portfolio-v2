// File: internal/domain/entities/action_log.go
package entities

import (
	"encoding/json"
	"time"
	"github.com/google/uuid"
)

// Action constants
const (
	ActionRead    = "read"
	ActionUnread  = "unread"
	ActionArchive = "archive"
	ActionRestore = "restore"
	ActionDelete  = "delete"
	ActionDismiss = "dismiss"
	ActionFlag    = "flag"
	ActionUnflag  = "unflag"
	ActionPin     = "pin"
	ActionUnpin   = "unpin"
)

// Source constants
const (
	ActionSourceUser   = "user"
	ActionSourceSystem = "system"
	ActionSourceAdmin  = "admin"
)

// NotificationActionLog records user actions on notifications for a strict audit trail.
type NotificationActionLog struct {
	ID             int64           `json:"id" gorm:"column:id;primaryKey"`
	NotificationID uuid.UUID       `json:"notification_id" gorm:"column:notification_id;type:uuid;not null;index" db:"notification_id"`
	UserID         uuid.UUID       `json:"user_id" gorm:"column:user_id;type:uuid;not null;index" db:"user_id"`
	UserType       string          `json:"user_type" gorm:"column:user_type;type:varchar(50);not null" db:"user_type"`
	Action         string          `json:"action" gorm:"column:action;type:varchar(50);not null;index" db:"action"`
	ActionDetails  json.RawMessage `json:"action_details" gorm:"column:action_details;type:jsonb;not null;default:'{}'" db:"action_details"`
	PreviousState  json.RawMessage `json:"previous_state,omitempty" gorm:"column:previous_state;type:jsonb" db:"previous_state"`
	NewState       json.RawMessage `json:"new_state,omitempty" gorm:"column:new_state;type:jsonb" db:"new_state"`
	Source         string          `json:"source" gorm:"column:source;type:varchar(50);not null;default:'user'" db:"source"`
	Channel        *string         `json:"channel,omitempty" gorm:"column:channel;type:varchar(50)" db:"channel"`
	IPAddress      *string         `json:"ip_address,omitempty" gorm:"column:ip_address;type:inet" db:"ip_address"`
	UserAgent      *string         `json:"user_agent,omitempty" gorm:"column:user_agent;type:text" db:"user_agent"`
	SessionID      *string         `json:"session_id,omitempty" gorm:"column:session_id;type:varchar(255)" db:"session_id"`
	RequestID      *string         `json:"request_id,omitempty" gorm:"column:request_id;type:varchar(255);index" db:"request_id"`
	CreatedAt      time.Time       `json:"created_at" gorm:"column:created_at;not null;index" db:"created_at"`
}

// TableName returns the exact PostgreSQL table name.
func (NotificationActionLog) TableName() string {
	return "notification_user_actions_log"
}

// NewActionLog instantiates a fully structured audit trace instance.
func NewActionLog(notificationID, userID uuid.UUID, userType, action, source string) *NotificationActionLog {
	return &NotificationActionLog{
		NotificationID: notificationID,
		UserID:         userID,
		UserType:       userType,
		Action:         action,
		Source:         source,
		ActionDetails:  json.RawMessage("{}"),
		CreatedAt:      time.Now().UTC(),
	}
}