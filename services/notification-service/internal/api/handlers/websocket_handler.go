// File: internal/api/handlers/websocket_handler.go
package handlers

import (
	"net/http"
	"os"
	"strings"
	"sync"
	"time"

	"github.com/gin-gonic/gin"
	"github.com/google/uuid"
	"github.com/gorilla/websocket"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/security"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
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

// WebSocketManager manages all active WebSocket connections concurrently and thread-safely
type WebSocketManager struct {
	upgrader    websocket.Upgrader
	connections map[string]map[string]*websocket.Conn // userID -> connectionID -> connection
	mu          sync.RWMutex
	jwtSecret   []byte
	jwtIssuer   string
	jwtAudience string
}

// WebSocketSession represents an active connection session
type WebSocketSession struct {
	ConnectionID string
	UserID       uuid.UUID
	UserType     string
	ConnectedAt  time.Time
	LastPing     time.Time
}

// NewWebSocketManager creates a new WebSocket manager instance
func NewWebSocketManager(jwtConfig *config.JWTConfig) *WebSocketManager {
	return &WebSocketManager{
		upgrader: websocket.Upgrader{
			ReadBufferSize:  1024,
			WriteBufferSize: 1024,
			CheckOrigin: func(r *http.Request) bool {
				origin := r.Header.Get("Origin")

				// Allow no origin (for non-browser clients like mobile apps)
				if origin == "" {
					return true
				}

				// Get allowed origins from environment
				allowedOrigins := os.Getenv("ALLOWED_ORIGINS")
				if allowedOrigins == "" {
					// Default to localhost for development
					allowedOrigins = "http://localhost:3000,http://localhost:5173,http://localhost:8080"
				}

				// Check if origin is in allowed list
				for _, allowed := range strings.Split(allowedOrigins, ",") {
					if strings.TrimSpace(allowed) == origin {
						return true
					}
				}

				// Log rejected origin for security monitoring
				logger.Warn("WebSocket connection rejected - origin not allowed",
					zap.String("origin", origin),
					zap.String("client_ip", r.RemoteAddr))
				return false
			},
		},
		connections: make(map[string]map[string]*websocket.Conn),
		jwtSecret:   []byte(jwtConfig.Secret),
		jwtIssuer:   jwtConfig.Issuer,
		jwtAudience: jwtConfig.Audience,
	}
}

// HandleWebSocket upgrades HTTP to WebSocket and authenticates the user
// HandleWebSocket godoc
// @Summary Open a real-time notification WebSocket
// @Description Connect with the JWT in the token query parameter.
// @Tags WebSocket
// @Param token query string true "JWT token"
// @Success 101 {string} string
// @Failure 401 {object} map[string]interface{}
// @Router /ws [get]
func (m *WebSocketManager) HandleWebSocket(c *gin.Context) {
	// Try to get token from Sec-WebSocket-Protocol header first (more secure)
	var token string
	protocols := c.GetHeader("Sec-WebSocket-Protocol")
	if protocols != "" {
		// Format: "bearer,<token>" or just "<token>"
		parts := strings.Split(protocols, ",")
		for _, part := range parts {
			part = strings.TrimSpace(part)
			if strings.HasPrefix(part, "bearer,") {
				token = strings.TrimPrefix(part, "bearer,")
				break
			} else if part != "" && !strings.Contains(part, ",") {
				// If no bearer prefix, treat as token directly
				token = part
				break
			}
		}
	}

	// Try cookie-based auth (most secure - HttpOnly)
	if token == "" {
		cookieToken, err := c.Cookie("access_token")
		if err == nil && cookieToken != "" {
			token = cookieToken
		}
	}

	// Try Authorization header
	if token == "" {
		authHeader := c.GetHeader("Authorization")
		if authHeader != "" {
			parts := strings.SplitN(authHeader, " ", 2)
			if len(parts) == 2 && strings.EqualFold(parts[0], "bearer") {
				token = parts[1]
			}
		}
	}

	// Fallback to query parameter for backward compatibility (deprecated).
	// Disabled by default in production to avoid JWT leakage via URL logs;
	// enable explicitly with WEBSOCKET_ALLOW_QUERY_TOKEN=true.
	if token == "" && m.allowQueryToken() {
		token = c.Query("token")
		if token != "" {
			logger.Warn("WebSocket authentication using deprecated query parameter - please migrate to Sec-WebSocket-Protocol header, cookie, or Authorization header",
				zap.String("client_ip", c.ClientIP()))
		}
	}

	if token == "" {
		logger.Warn("WebSocket connection rejected: missing token")
		c.JSON(http.StatusUnauthorized, gin.H{
			"error":   "unauthorized",
			"message": "Authentication token required in Sec-WebSocket-Protocol header, cookie, Authorization header, or token query parameter",
		})
		return
	}

	// Parse and validate JWT
	userID, userType, err := m.validateJWT(token)
	if err != nil {
		logger.Warn("WebSocket connection rejected: invalid token",
			zap.Error(err),
			zap.String("client_ip", c.ClientIP()))
		c.JSON(http.StatusUnauthorized, gin.H{
			"error":   "unauthorized",
			"message": "Invalid or expired token",
		})
		return
	}

	// Upgrade HTTP to WebSocket
	conn, err := m.upgrader.Upgrade(c.Writer, c.Request, nil)
	if err != nil {
		logger.Error("Failed to upgrade to WebSocket",
			zap.Error(err),
			zap.String("user_id", userID.String()))
		return
	}

	// Register connection
	connectionID := uuid.New().String()
	m.registerConnection(userID.String(), connectionID, conn)

	logger.Info("WebSocket client connected",
		zap.String("user_id", userID.String()),
		zap.String("user_type", userType),
		zap.String("connection_id", connectionID))

	// Send connection confirmation
	_ = m.sendMessage(conn, WSMessageTypeConnected, map[string]interface{}{
		"message":       "WebSocket connection established",
		"connection_id": connectionID,
		"user_id":       userID.String(),
		"timestamp":     time.Now().UTC(),
	})

	// Handle connection lifecycle
	m.handleConnection(conn, userID.String(), connectionID)
}

// validateJWT parses and validates the JWT token
func (m *WebSocketManager) validateJWT(tokenString string) (uuid.UUID, string, error) {
	return security.ValidateToken(tokenString, &config.JWTConfig{
		Secret:   string(m.jwtSecret),
		Issuer:   m.jwtIssuer,
		Audience: m.jwtAudience,
	})
}

// registerConnection adds a connection to the manager
func (m *WebSocketManager) registerConnection(userID, connectionID string, conn *websocket.Conn) {
	m.mu.Lock()
	defer m.mu.Unlock()
	if m.connections[userID] == nil {
		m.connections[userID] = make(map[string]*websocket.Conn)
	}
	m.connections[userID][connectionID] = conn
}

// unregisterConnection removes a connection from the manager
func (m *WebSocketManager) unregisterConnection(userID, connectionID string) {
	m.mu.Lock()
	defer m.mu.Unlock()
	if connections, exists := m.connections[userID]; exists {
		delete(connections, connectionID)
		if len(connections) == 0 {
			delete(m.connections, userID)
		}
	}
}

// handleConnection manages a single WebSocket connection lifecycle
func (m *WebSocketManager) handleConnection(conn *websocket.Conn, userID, connectionID string) {
	defer func() {
		m.unregisterConnection(userID, connectionID)
		conn.Close()
		logger.Info("WebSocket client disconnected",
			zap.String("user_id", userID),
			zap.String("connection_id", connectionID))
	}()

	// Set read deadline and pong handler
	_ = conn.SetReadDeadline(time.Now().Add(60 * time.Second))
	conn.SetPongHandler(func(string) error {
		_ = conn.SetReadDeadline(time.Now().Add(60 * time.Second))
		return nil
	})

	// Start ping ticker
	pingTicker := time.NewTicker(30 * time.Second)
	defer pingTicker.Stop()

	// Channel to signal done
	done := make(chan struct{})

	// Read messages in goroutine
	go func() {
		for {
			var msg map[string]interface{}
			err := conn.ReadJSON(&msg)
			if err != nil {
				close(done)
				return
			}
			m.handleClientMessage(userID, msg)
		}
	}()

	// Main loop: send pings and wait for done
	for {
		select {
		case <-pingTicker.C:
			if err := m.sendMessage(conn, WSMessageTypePing, map[string]interface{}{
				"timestamp": time.Now().UTC(),
			}); err != nil {
				logger.Debug("Failed to send ping, closing connection",
					zap.String("user_id", userID),
					zap.String("connection_id", connectionID),
					zap.Error(err))
				return
			}
		case <-done:
			return
		}
	}
}

// handleClientMessage processes messages received from WebSocket clients
func (m *WebSocketManager) handleClientMessage(userID string, msg map[string]interface{}) {
	msgType, ok := msg["type"].(string)
	if !ok {
		return
	}

	switch msgType {
	case WSMessageTypePong:
		logger.Debug("Received pong from client", zap.String("user_id", userID))
	case WSMessageTypeReadReceipt:
		if notificationID, ok := msg["notification_id"].(string); ok {
			logger.Debug("Received read receipt",
				zap.String("user_id", userID),
				zap.String("notification_id", notificationID))
		}
	default:
		logger.Debug("Unknown WebSocket message type",
			zap.String("user_id", userID),
			zap.String("type", msgType))
	}
}

// sendMessage sends a message to a single connection
func (m *WebSocketManager) sendMessage(conn *websocket.Conn, msgType string, data interface{}) error {
	message := map[string]interface{}{
		"type":      msgType,
		"data":      data,
		"timestamp": time.Now().UTC(),
	}
	return conn.WriteJSON(message)
}

// allowQueryToken reports whether the deprecated ?token= query parameter may be
// used for WebSocket authentication. Explicit WEBSOCKET_ALLOW_QUERY_TOKEN env
// wins; otherwise query-token auth is allowed outside production only.
func (m *WebSocketManager) allowQueryToken() bool {
	if v := os.Getenv("WEBSOCKET_ALLOW_QUERY_TOKEN"); v != "" {
		return strings.EqualFold(v, "true")
	}
	return os.Getenv("APP_ENV") != "production"
}

// BroadcastToUser sends a message to all connections of a specific user
func (m *WebSocketManager) BroadcastToUser(userID string, message interface{}) {
	m.mu.RLock()
	connections, exists := m.connections[userID]
	m.mu.RUnlock()
	if !exists {
		logger.Debug("No active connections for user", zap.String("user_id", userID))
		return
	}

	var wg sync.WaitGroup
	for connID, conn := range connections {
		wg.Add(1)
		go func(connectionID string, connection *websocket.Conn) {
			defer wg.Done()
			if err := m.sendMessage(connection, WSMessageTypeNotification, message); err != nil {
				logger.Warn("Failed to send message to connection, removing",
					zap.String("user_id", userID),
					zap.String("connection_id", connectionID),
					zap.Error(err))
				m.unregisterConnection(userID, connectionID)
				connection.Close()
			}
		}(connID, conn)
	}
	wg.Wait()
}

// BroadcastToAll sends a message to all connected users
func (m *WebSocketManager) BroadcastToAll(message interface{}) {
	// Snapshot connections under lock, then send without holding it so that
	// register/unregister operations are not blocked by network I/O.
	type target struct {
		userID string
		connID string
		conn   *websocket.Conn
	}

	m.mu.RLock()
	targets := make([]target, 0)
	for userID, connections := range m.connections {
		for connID, conn := range connections {
			targets = append(targets, target{userID: userID, connID: connID, conn: conn})
		}
	}
	m.mu.RUnlock()

	for _, t := range targets {
		if err := m.sendMessage(t.conn, WSMessageTypeNotification, message); err != nil {
			logger.Warn("Failed to broadcast to user",
				zap.String("user_id", t.userID),
				zap.String("connection_id", t.connID),
				zap.Error(err))
		}
	}
}

// SendUnreadCountUpdate sends unread count update to a specific user
func (m *WebSocketManager) SendUnreadCountUpdate(userID string, count int64) {
	m.BroadcastToUser(userID, map[string]interface{}{
		"type":         WSMessageTypeUnreadCountUpdate,
		"unread_count": count,
	})
}

// GetConnectionCount returns the total number of active connections
func (m *WebSocketManager) GetConnectionCount() int {
	m.mu.RLock()
	defer m.mu.RUnlock()
	count := 0
	for _, connections := range m.connections {
		count += len(connections)
	}
	return count
}
