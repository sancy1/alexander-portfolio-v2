// // File: internal/infrastructure/database/connection.go
// package database

// import (
// 	"context"
// 	"fmt"
// 	"time"

// 	"github.com/jmoiron/sqlx"
// 	_ "github.com/lib/pq" // Native PostgreSQL driver registration
// 	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
// 	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
// 	"go.uber.org/zap"
// )

// // DetailedHealth holds connection metrics and verification performance stats
// type DetailedHealth struct {
// 	IsHealthy  bool          `json:"is_healthy"`
// 	Latency    time.Duration `json:"latency"`
// 	OpenConns  int           `json:"open_connections"`
// 	IdleConns  int           `json:"idle_connections"`
// 	InUseConns int           `json:"in_use_connections"`
// }

// // DatabaseConnection manages the enhanced sqlx connection pool integration
// type DatabaseConnection struct {
// 	DB     *sqlx.DB
// 	Config *config.Config
// }

// // NewDatabaseConnection configures and executes a resilient database connection sequence
// func NewDatabaseConnection(cfg *config.Config) (*DatabaseConnection, error) {
// 	logger.Info("Initializing database manager integration routing...", zap.String("provider", cfg.Database.Provider))

// 	conn := &DatabaseConnection{
// 		Config: cfg,
// 	}

// 	// Execute your production-grade backoff connection loop
// 	if err := conn.connectWithRetry(); err != nil {
// 		return nil, fmt.Errorf("failed to complete connection retry loop: %w", err)
// 	}

// 	conn.configurePool()

// 	// Direct inline heartbeat validation check
// 	ctx, cancel := context.WithTimeout(context.Background(), 10*time.Second)
// 	defer cancel()

// 	if err := conn.DB.PingContext(ctx); err != nil {
// 		_ = conn.Close()
// 		return nil, fmt.Errorf("database heartbeat handshake failed: %w", err)
// 	}

// 	return conn, nil
// }

// // connectWithRetry handles robust connection setups with progressive backoffs
// func (c *DatabaseConnection) connectWithRetry() error {
// 	maxRetries := c.Config.Database.MaxRetries
// 	if maxRetries <= 0 {
// 		maxRetries = 6
// 	}
// 	delay := c.Config.Database.RetryDelay
// 	if delay <= 0 {
// 		delay = 2 * time.Second
// 	}
// 	multiplier := c.Config.Database.BackoffMultiplier
// 	if multiplier <= 0 {
// 		multiplier = 1.5
// 	}

// 	var err error
// 	for i := 1; i <= maxRetries; i++ {
// 		logger.Info(fmt.Sprintf("🔄 Attempting database connection pool initialization (%d/%d)...", i, maxRetries))

// 		// Uses DSN dynamically evaluated out of your configuration layout structures
// 		db, connErr := sqlx.Connect("postgres", c.Config.Database.DSN())
// 		if connErr == nil {
// 			c.DB = db
// 			logger.Info("🚀 Relational database backend layers linked successfully.")
// 			return nil
// 		}

// 		err = connErr
// 		logger.Warn(fmt.Sprintf("⚠️ Connection attempt failed: %v. Retrying in %v...", err, delay))
// 		time.Sleep(delay)
// 		delay = time.Duration(float64(delay) * multiplier)
// 	}

// 	return fmt.Errorf("exhausted all reconnection attempts across backing infrastructure: %w", err)
// }

// // configurePool assigns pool size scaling attributes safely
// func (c *DatabaseConnection) configurePool() {
// 	c.DB.SetMaxOpenConns(c.Config.Database.MaxOpenConns)
// 	c.DB.SetMaxIdleConns(c.Config.Database.MaxIdleConns)
// 	c.DB.SetConnMaxLifetime(c.Config.Database.ConnMaxLifetime)
// 	c.DB.SetConnMaxIdleTime(c.Config.Database.ConnMaxIdleTime)
// }

// // Close terminates active background pooling resources cleanly
// func (c *DatabaseConnection) Close() error {
// 	if c.DB != nil {
// 		return c.DB.Close()
// 	}
// 	return nil
// }

// // GetStats returns current system pooling properties for telemetry usage
// func (c *DatabaseConnection) GetStats() map[string]interface{} {
// 	stats := c.DB.Stats()
// 	return map[string]interface{}{
// 		"max_open_connections": c.Config.Database.MaxOpenConns,
// 		"open_connections":     stats.OpenConnections,
// 		"idle_connections":     stats.Idle,
// 		"in_use_connections":   stats.InUse,
// 	}
// }

// // IsHealthy validates basic alive flags instantly
// func (c *DatabaseConnection) IsHealthy(ctx context.Context) bool {
// 	if c.DB == nil {
// 		return false
// 	}
// 	return c.DB.PingContext(ctx) == nil
// }

// // GetDetailedHealth evaluates platform health markers and returns precise engine timings
// func (c *DatabaseConnection) GetDetailedHealth(ctx context.Context) DetailedHealth {
// 	stats := c.DB.Stats()
// 	health := DetailedHealth{
// 		IsHealthy:  false,
// 		OpenConns:  stats.OpenConnections,
// 		IdleConns:  stats.Idle,
// 		InUseConns: stats.InUse,
// 	}

// 	start := time.Now()
// 	var dummy int
// 	// Neon optimized swift execution heartbeat check
// 	err := c.DB.QueryRowContext(ctx, "SELECT 1").Scan(&dummy)
// 	if err == nil {
// 		health.IsHealthy = true
// 		health.Latency = time.Since(start)
// 	}

// 	return health
// }

// File: internal/infrastructure/database/connection.go
package database

import (
	"context"
	"fmt"
	"strings"
	"time"

	"github.com/jmoiron/sqlx"
	_ "github.com/lib/pq" // Native PostgreSQL driver registration
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
	"go.uber.org/zap"
)

// DetailedHealth holds connection metrics and verification performance stats
type DetailedHealth struct {
	IsHealthy  bool          `json:"is_healthy"`
	Latency    time.Duration `json:"latency"`
	OpenConns  int           `json:"open_connections"`
	IdleConns  int           `json:"idle_connections"`
	InUseConns int           `json:"in_use_connections"`
}

// DatabaseConnection manages the enhanced sqlx connection pool integration
type DatabaseConnection struct {
	DB     *sqlx.DB
	Config *config.Config
}

// NewDatabaseConnection configures and executes a resilient database connection sequence
func NewDatabaseConnection(cfg *config.Config) (*DatabaseConnection, error) {
	logger.Info("Initializing database manager integration routing...", zap.String("provider", cfg.Database.Provider))

	conn := &DatabaseConnection{
		Config: cfg,
	}

	// Execute your production-grade backoff connection loop
	if err := conn.connectWithRetry(); err != nil {
		return nil, fmt.Errorf("failed to complete connection retry loop: %w", err)
	}

	conn.configurePool()

	// Direct inline heartbeat validation check
	ctx, cancel := context.WithTimeout(context.Background(), 10*time.Second)
	defer cancel()

	if err := conn.DB.PingContext(ctx); err != nil {
		_ = conn.Close()
		return nil, fmt.Errorf("database heartbeat handshake failed: %w", err)
	}

	return conn, nil
}

// connectWithRetry handles robust connection setups with progressive backoffs
func (c *DatabaseConnection) connectWithRetry() error {
	maxRetries := c.Config.Database.MaxRetries
	if maxRetries <= 0 {
		maxRetries = 6
	}
	delay := c.Config.Database.RetryDelay
	if delay <= 0 {
		delay = 2 * time.Second
	}
	multiplier := c.Config.Database.BackoffMultiplier
	if multiplier <= 0 {
		multiplier = 1.5
	}

	// Formulate DSN and explicitly append search_path=notification for the pq driver
	dsn := c.Config.Database.DSN()
	if !strings.Contains(dsn, "search_path=") {
		if strings.Contains(dsn, "?") {
			dsn += "&search_path=notification"
		} else {
			dsn += "?search_path=notification"
		}
	}

	var err error
	for i := 1; i <= maxRetries; i++ {
		logger.Info(fmt.Sprintf("🔄 Attempting database connection pool initialization (%d/%d)...", i, maxRetries))

		// Uses DSN with search_path injected natively
		db, connErr := sqlx.Connect("postgres", dsn)
		if connErr == nil {
			c.DB = db
			logger.Info("🚀 Relational database backend layers linked successfully.")
			return nil
		}

		err = connErr
		logger.Warn(fmt.Sprintf("⚠️ Connection attempt failed: %v. Retrying in %v...", err, delay))
		time.Sleep(delay)
		delay = time.Duration(float64(delay) * multiplier)
	}

	return fmt.Errorf("exhausted all reconnection attempts across backing infrastructure: %w", err)
}

// configurePool assigns pool size scaling attributes safely
func (c *DatabaseConnection) configurePool() {
	c.DB.SetMaxOpenConns(c.Config.Database.MaxOpenConns)
	c.DB.SetMaxIdleConns(c.Config.Database.MaxIdleConns)
	c.DB.SetConnMaxLifetime(c.Config.Database.ConnMaxLifetime)
	c.DB.SetConnMaxIdleTime(c.Config.Database.ConnMaxIdleTime)
}

// Close terminates active background pooling resources cleanly
func (c *DatabaseConnection) Close() error {
	if c.DB != nil {
		return c.DB.Close()
	}
	return nil
}

// GetStats returns current system pooling properties for telemetry usage
func (c *DatabaseConnection) GetStats() map[string]interface{} {
	stats := c.DB.Stats()
	return map[string]interface{}{
		"max_open_connections": c.Config.Database.MaxOpenConns,
		"open_connections":     stats.OpenConnections,
		"idle_connections":     stats.Idle,
		"in_use_connections":   stats.InUse,
	}
}

// IsHealthy validates basic alive flags instantly
func (c *DatabaseConnection) IsHealthy(ctx context.Context) bool {
	if c.DB == nil {
		return false
	}
	return c.DB.PingContext(ctx) == nil
}

// GetDetailedHealth evaluates platform health markers and returns precise engine timings
func (c *DatabaseConnection) GetDetailedHealth(ctx context.Context) DetailedHealth {
	stats := c.DB.Stats()
	health := DetailedHealth{
		IsHealthy:  false,
		OpenConns:  stats.OpenConnections,
		IdleConns:  stats.Idle,
		InUseConns: stats.InUse,
	}

	start := time.Now()
	var dummy int
	// Neon optimized swift execution heartbeat check
	err := c.DB.QueryRowContext(ctx, "SELECT 1").Scan(&dummy)
	if err == nil {
		health.IsHealthy = true
		health.Latency = time.Since(start)
	}

	return health
}