package main

import (
	"database/sql"
	"fmt"
	"os"

	_ "github.com/lib/pq"
)

func main() {
	// Get database URL from environment
	dbURL := os.Getenv("DATABASE_URL")
	if dbURL == "" {
		fmt.Println("ERROR: DATABASE_URL environment variable not set")
		os.Exit(1)
	}

	// Connect to database
	db, err := sql.Open("postgres", dbURL)
	if err != nil {
		fmt.Printf("ERROR: Failed to connect to database: %v\n", err)
		os.Exit(1)
	}
	defer db.Close()

	// Test connection
	if err := db.Ping(); err != nil {
		fmt.Printf("ERROR: Failed to ping database: %v\n", err)
		os.Exit(1)
	}

	fmt.Println("Connected to database successfully")

	// Read migration file
	migrationSQL, err := os.ReadFile("migrations/007_add_content_updated_routing.sql")
	if err != nil {
		fmt.Printf("ERROR: Failed to read migration file: %v\n", err)
		os.Exit(1)
	}

	// Execute migration
	fmt.Println("Executing migration: 007_add_content_updated_routing.sql")
	_, err = db.Exec(string(migrationSQL))
	if err != nil {
		fmt.Printf("ERROR: Failed to execute migration: %v\n", err)
		os.Exit(1)
	}

	fmt.Println("Migration executed successfully!")

	// Verify the routing config was added
	var count int
	err = db.QueryRow(`
		SELECT COUNT(*) 
		FROM notification.event_routing_config 
		WHERE source_service = 'landing-page-service' 
		AND event_type = 'content.updated'
	`).Scan(&count)

	if err != nil {
		fmt.Printf("ERROR: Failed to verify migration: %v\n", err)
		os.Exit(1)
	}

	fmt.Printf("Verification: Found %d routing config(s) for content.updated\n", count)

	if count > 0 {
		fmt.Println("✅ Routing configuration for content.updated added successfully!")
	} else {
		fmt.Println("❌ Routing configuration not found!")
		os.Exit(1)
	}
}
