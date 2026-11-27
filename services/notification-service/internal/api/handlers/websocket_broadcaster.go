// File: internal/api/handlers/websocket_broadcaster.go
package handlers

// WebSocketBroadcaster defines the formal presentation tier contract for driving live system socket feeds
type WebSocketBroadcaster interface {
	BroadcastToUser(userID string, message interface{})
}

// NoOpWebSocketBroadcaster implements a structural fallback pattern to preserve runtime processing agility
type NoOpWebSocketBroadcaster struct{}

// BroadcastToUser safely ignores the payload distribution when presentation sockets have not yet attached
func (n *NoOpWebSocketBroadcaster) BroadcastToUser(userID string, message interface{}) {
	// Structural abstract placeholder - intentionally left clear until implementation shifts in Phase 17
}
