// File: internal/domain/entities/websocket.go
package entities

import (
	"time"
	"github.com/google/uuid"
)

// WebSocket message type constants
const (
	WSMessageTypeConnected         = "connected"
	WSMessageTypeNotification      = "notification"
	WSMessageTypeUnreadCountUpdate = "unread_count_update"
	WSMessageTypePing              = "ping"
	WSMessageTypePong              = "pong"
	WSMessageTypeReadReceipt       = "read_receipt"
)

// WebSocketMessage represents a message sent over WebSocket to frontend clients.
// This structure handles zero-refresh real-time payloads.
type WebSocketMessage struct {
	Type      string      `json:"type"`
	Data      interface{} `json:"data"` // Flexible layout to handle objects, counts, or event strings
	UserID    uuid.UUID   `json:"user_id"`
	Timestamp time.Time   `json:"timestamp"`
}

// WebSocketSession represents an active in-memory WebSocket connection state.
// Note: This does not contain GORM tags as it is managed purely in RAM connection registries.
type WebSocketSession struct {
	ID          string    `json:"id"`
	UserID      uuid.UUID `json:"user_id"`
	UserType    string    `json:"user_type"`
	ConnectedAt time.Time `json:"connected_at"`
	LastPing    time.Time `json:"last_ping"`
	UserAgent   string    `json:"user_agent,omitempty"`
	IPAddress   string    `json:"ip_address,omitempty"`
}

// NewWebSocketMessage instantiates a structured message frame using a clean UTC clock lock.
func NewWebSocketMessage(msgType string, data interface{}, userID uuid.UUID) *WebSocketMessage {
	return &WebSocketMessage{
		Type:      msgType,
		Data:      data,
		UserID:    userID,
		Timestamp: time.Now().UTC(),
	}
}