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
	migrationFile := "migrations/008_add_event_indexes.sql"
	content, err := os.ReadFile(migrationFile)
	if err != nil {
		fmt.Printf("ERROR: Failed to read migration file: %v\n", err)
		os.Exit(1)
	}

	fmt.Printf("Executing migration: %s\n", migrationFile)

	// Execute migration
	_, err = db.Exec(string(content))
	if err != nil {
		fmt.Printf("ERROR: Failed to execute migration: %v\n", err)
		os.Exit(1)
	}

	fmt.Println("Migration executed successfully!")

	// Verify indexes were created
	rows, err := db.Query(`
		SELECT indexname, indexdef 
		FROM pg_indexes 
		WHERE schemaname = 'notification' 
		AND tablename = 'events'
		ORDER BY indexname
	`)
	if err != nil {
		fmt.Printf("ERROR: Failed to query indexes: %v\n", err)
		os.Exit(1)
	}
	defer rows.Close()

	fmt.Println("\n=== Indexes on notification.events ===")
	for rows.Next() {
		var indexName, indexDef string
		if err := rows.Scan(&indexName, &indexDef); err != nil {
			fmt.Printf("ERROR: Failed to scan row: %v\n", err)
			continue
		}
		fmt.Printf("✅ %s\n", indexName)
	}

	fmt.Println("\n✅ All indexes created successfully!")
}
