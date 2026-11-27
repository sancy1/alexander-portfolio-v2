// File: cmd/check_outbox/main.go
// Purpose: Check landing-page-service outbox messages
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

	ctx, cancel := context.WithTimeout(context.Background(), 10*time.Second)
	defer cancel()

	// Check if landing_page schema exists
	var schemaExists bool
	err = db.GetContext(ctx, &schemaExists, `
		SELECT EXISTS (
			SELECT FROM information_schema.schemata 
			WHERE schema_name = 'landing_page'
		)
	`)
	if err != nil {
		log.Fatalf("Failed to check schema: %v", err)
	}

	if !schemaExists {
		fmt.Println("✗ landing_page schema does not exist in this database")
		fmt.Println("The landing-page-service likely uses a different database")
		return
	}

	// Check outbox_messages table
	var tableExists bool
	err = db.GetContext(ctx, &tableExists, `
		SELECT EXISTS (
			SELECT FROM information_schema.tables 
			WHERE table_schema = 'landing_page' 
			AND table_name = 'outbox_messages'
		)
	`)
	if err != nil {
		log.Fatalf("Failed to check table: %v", err)
	}

	if !tableExists {
		fmt.Println("✗ landing_page.outbox_messages table does not exist")
		return
	}

	// Query recent outbox messages
	type OutboxMessage struct {
		ID          string    `db:"id"`
		EventType   string    `db:"event_type"`
		RoutingKey  string    `db:"routing_key"`
		CreatedAt   time.Time `db:"created_at"`
		IsProcessed bool      `db:"is_processed"`
	}

	var messages []OutboxMessage
	err = db.SelectContext(ctx, &messages, `
		SELECT id, event_type, routing_key, created_at, is_processed
		FROM landing_page.outbox_messages
		ORDER BY created_at DESC
		LIMIT 10
	`)
	if err != nil {
		log.Fatalf("Failed to query outbox: %v", err)
	}

	fmt.Printf("Found %d outbox messages:\n\n", len(messages))
	for i, msg := range messages {
		fmt.Printf("%d. ID: %s\n", i+1, msg.ID)
		fmt.Printf("   Event Type: %s\n", msg.EventType)
		fmt.Printf("   Routing Key: %s\n", msg.RoutingKey)
		fmt.Printf("   Created: %s\n", msg.CreatedAt.Format("2006-01-02 15:04:05"))
		fmt.Printf("   Processed: %v\n\n", msg.IsProcessed)
	}

	// Check for test.notification events specifically
	var testCount int
	err = db.GetContext(ctx, &testCount, `
		SELECT COUNT(*)
		FROM landing_page.outbox_messages
		WHERE event_type = 'test.notification'
	`)
	if err != nil {
		log.Fatalf("Failed to count test notifications: %v", err)
	}

	fmt.Printf("Test notification events found: %d\n", testCount)
}
