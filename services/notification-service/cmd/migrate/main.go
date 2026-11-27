// File: cmd/migrate/main.go
// Purpose: Run database migrations for notification-service
// Layer: Command Line Tool

package main

import (
	"context"
	"fmt"
	"log"
	"os"
	"time"

	"github.com/jmoiron/sqlx"
	_ "github.com/lib/pq"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/config"
)

func main() {
	// Load configuration
	cfg, err := config.Load("")
	if err != nil {
		log.Fatalf("Failed to load config: %v", err)
	}

	// Connect to database
	db, err := sqlx.Connect("postgres", cfg.Database.DSN())
	if err != nil {
		log.Fatalf("Failed to connect to database: %v", err)
	}
	defer db.Close()

	// Test connection
	ctx, cancel := context.WithTimeout(context.Background(), 10*time.Second)
	defer cancel()

	if err := db.PingContext(ctx); err != nil {
		log.Fatalf("Failed to ping database: %v", err)
	}

	fmt.Println("✓ Connected to database successfully")

	// Read and execute migration
	migrationSQL := `
-- Create the events table
CREATE TABLE IF NOT EXISTS notification.events (
    id              uuid        PRIMARY KEY DEFAULT gen_random_uuid(),
    event_id        uuid        NOT NULL,
    event_type      varchar(255) NOT NULL,
    source_service  varchar(100) NOT NULL,
    user_id         uuid,
    user_type       varchar(50),
    payload         jsonb       NOT NULL,
    metadata        jsonb,
    processed_at    timestamptz,
    created_at      timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Create indexes
CREATE INDEX IF NOT EXISTS ix_events_event_id ON notification.events(event_id);
CREATE INDEX IF NOT EXISTS ix_events_event_type ON notification.events(event_type);
CREATE INDEX IF NOT EXISTS ix_events_source_service ON notification.events(source_service);
CREATE INDEX IF NOT EXISTS ix_events_user_id ON notification.events(user_id) WHERE user_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_events_created_at ON notification.events(created_at DESC);
CREATE INDEX IF NOT EXISTS ix_events_processed_at ON notification.events(processed_at) WHERE processed_at IS NULL;
CREATE INDEX IF NOT EXISTS ix_events_source_type ON notification.events(source_service, event_type);
CREATE INDEX IF NOT EXISTS ix_events_user_type ON notification.events(user_id, event_type) WHERE user_id IS NOT NULL;
`

	fmt.Println("Running migration...")
	_, err = db.ExecContext(ctx, migrationSQL)
	if err != nil {
		log.Fatalf("Failed to run migration: %v", err)
	}

	fmt.Println("✓ Migration completed successfully!")
	fmt.Println("✓ Events table created with indexes")

	// Verify table exists
	var tableExists bool
	err = db.GetContext(ctx, &tableExists, `
		SELECT EXISTS (
			SELECT FROM information_schema.tables 
			WHERE table_schema = 'notification' 
			AND table_name = 'events'
		)
	`)
	if err != nil {
		log.Fatalf("Failed to verify table: %v", err)
	}

	if tableExists {
		fmt.Println("✓ Verified: notification.events table exists")
	} else {
		fmt.Println("✗ Warning: Table verification failed")
		os.Exit(1)
	}
}
