// File: cmd/run_routing_migration/main.go
// Purpose: Run routing configuration migration for media.deleted event
// Layer: Command Line Tool

package main

import (
	"context"
	"fmt"
	"log"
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

	// Run routing configuration migration
	migrationSQL := `
INSERT INTO notification.event_routing_config (
    source_service,
    event_type,
    event_version,
    notification_type,
    priority,
    title_template,
    message_template,
    is_active,
    created_at,
    updated_at
) VALUES (
    'landing-page-service',
    'media.deleted',
    '1.0',
    'media_delete',
    'high',
    'Media Deleted',
    'A media asset has been deleted from the landing page',
    true,
    NOW(),
    NOW()
) ON CONFLICT (source_service, event_type, event_version) DO NOTHING;
`

	fmt.Println("Running routing configuration migration...")
	_, err = db.ExecContext(ctx, migrationSQL)
	if err != nil {
		log.Fatalf("Failed to run migration: %v", err)
	}

	fmt.Println("✓ Routing configuration migration completed successfully!")
	fmt.Println("✓ media.deleted routing configuration added")

	// Verify routing configuration exists
	var count int
	err = db.GetContext(ctx, &count, `
		SELECT COUNT(*) FROM notification.event_routing_config
		WHERE source_service = 'landing-page-service'
		AND event_type = 'media.deleted'
	`)
	if err != nil {
		log.Fatalf("Failed to verify routing configuration: %v", err)
	}

	if count > 0 {
		fmt.Println("✓ Verified: media.deleted routing configuration exists")
	} else {
		fmt.Println("✗ Warning: Routing configuration verification failed")
	}
}
