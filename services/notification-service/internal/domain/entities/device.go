// File: internal/domain/entities/device.go
package entities

import (
	"time"
	"github.com/google/uuid"
)

// Device type constants
const (
	DeviceTypeiOS     = "ios"
	DeviceTypeAndroid = "android"
	DeviceTypeWeb     = "web"
	DeviceTypeDesktop = "desktop"
)

// Push provider constants
const (
	PushProviderFCM     = "fcm"
	PushProviderAPNS    = "apns"
	PushProviderWebPush = "webpush"
)

// UserDeviceRegistry stores active push notification routing vectors and metadata for user devices.
type UserDeviceRegistry struct {
	ID                 uuid.UUID  `json:"id" gorm:"column:id;type:uuid;primaryKey" db:"id"`
	UserID             uuid.UUID  `json:"user_id" gorm:"column:user_id;type:uuid;not null;uniqueIndex:idx_user_device,priority:1" db:"user_id"`
	UserType           string     `json:"user_type" gorm:"column:user_type;type:varchar(50);not null" db:"user_type"`
	DeviceID           string     `json:"device_id" gorm:"column:device_id;type:varchar(255);not null;uniqueIndex:idx_user_device,priority:2" db:"device_id"`
	DeviceName         *string    `json:"device_name,omitempty" gorm:"column:device_name;type:varchar(255)" db:"device_name"`
	DeviceType         *string    `json:"device_type,omitempty" gorm:"column:device_type;type:varchar(50)" db:"device_type"`
	DeviceModel        *string    `json:"device_model,omitempty" gorm:"column:device_model;type:varchar(100)" db:"device_model"`
	OSVersion          *string    `json:"os_version,omitempty" gorm:"column:os_version;type:varchar(50)" db:"os_version"`
	AppVersion         *string    `json:"app_version,omitempty" gorm:"column:app_version;type:varchar(50)" db:"app_version"`
	PushToken          string     `json:"push_token" gorm:"column:push_token;type:varchar(500);not null" db:"push_token"`
	PushProvider       *string    `json:"push_provider,omitempty" gorm:"column:push_provider;type:varchar(50)" db:"push_provider"`
	IsActive           bool       `json:"is_active" gorm:"column:is_active;not null;default:true" db:"is_active"`
	LastKnownLatitude  *float64   `json:"last_known_latitude,omitempty" gorm:"column:last_known_latitude;type:numeric" db:"last_known_latitude"`
	LastKnownLongitude *float64   `json:"last_known_longitude,omitempty" gorm:"column:last_known_longitude;type:numeric" db:"last_known_longitude"`
	Timezone           *string    `json:"timezone,omitempty" gorm:"column:timezone;type:varchar(50)" db:"timezone"`
	Language           *string    `json:"language,omitempty" gorm:"column:language;type:varchar(10)" db:"language"`
	CreatedAt          time.Time  `json:"created_at" gorm:"column:created_at;not null" db:"created_at"`
	UpdatedAt          *time.Time `json:"updated_at,omitempty" gorm:"column:updated_at" db:"updated_at"`
	LastActiveAt       *time.Time `json:"last_active_at,omitempty" gorm:"column:last_active_at" db:"last_active_at"`
	LastFailedAt       *time.Time `json:"last_failed_at,omitempty" gorm:"column:last_failed_at" db:"last_failed_at"`
}

// TableName returns the exact PostgreSQL table name.
func (UserDeviceRegistry) TableName() string {
	return "user_device_registry"
}

// Registry status and timestamp mutators
func (d *UserDeviceRegistry) MarkAsActive() {
	now := time.Now().UTC()
	d.IsActive = true
	d.LastActiveAt = &now
	d.UpdatedAt = &now
}

func (d *UserDeviceRegistry) MarkAsInactive() {
	now := time.Now().UTC()
	d.IsActive = false
	d.UpdatedAt = &now
}

func (d *UserDeviceRegistry) UpdateLastActive() {
	now := time.Now().UTC()
	d.LastActiveAt = &now
	d.UpdatedAt = &now
}

func (d *UserDeviceRegistry) MarkAsFailed() {
	now := time.Now().UTC()
	d.LastFailedAt = &now
	d.UpdatedAt = &now
}