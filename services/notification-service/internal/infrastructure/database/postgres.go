// File: internal/infrastructure/database/postgres.go
// Purpose: Database connection management and migration handling
// Layer: Infrastructure

package database

import (
	"context"
	"fmt"
	"time"

	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/migrations"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
)

// PostgresDB extends our unified DatabaseConnection pool manager
type PostgresDB struct {
	Conn *DatabaseConnection
}

// NewPostgresDB initializes the sqlx connection manager and executes migrations
func NewPostgresDB(cfg *config.Config) (*PostgresDB, error) {
	dbConn, err := NewDatabaseConnection(cfg)
	if err != nil {
		return nil, fmt.Errorf("failed to spin up core database connectivity engine: %w", err)
	}

	db := &PostgresDB{
		Conn: dbConn,
	}

	ctx, cancel := context.WithTimeout(context.Background(), 15*time.Second)
	defer cancel()

	// Verify database connection health
	if err := db.Conn.DB.PingContext(ctx); err != nil {
		_ = db.Close()
		return nil, fmt.Errorf("database connectivity health check failed: %w", err)
	}

	logger.Info("✅ Database connection pool successfully verified.")

	// Execute transactional structural setup
	if err := db.Migrate(ctx); err != nil {
		_ = db.Close()
		return nil, fmt.Errorf("schema auto-migration engine execution pass aborted: %w", err)
	}

	return db, nil
}

// Migrate reads embedded initialization schema scripts and executes them
func (db *PostgresDB) Migrate(ctx context.Context) error {
	logger.Info("🔄 Inspecting data storage layer structures. Syncing migrations...")

	// Execute raw schema DDL script directly through our active sqlx pool manager
	_, err := db.Conn.DB.ExecContext(ctx, migrations.InitSchemaSQL)
	if err != nil {
		return fmt.Errorf("failed executing initialization schema sequence: %w", err)
	}

	logger.Info("✅ Database schema is verified and fully up-to-date.")
	return nil
}

// Close gracefully terminates the shared connection pool
func (db *PostgresDB) Close() error {
	if db.Conn != nil {
		return db.Conn.Close()
	}
	return nil
}