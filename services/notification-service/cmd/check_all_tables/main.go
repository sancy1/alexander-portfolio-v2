package main

import (
	"database/sql"
	"fmt"
	"log"

	_ "github.com/lib/pq"
)

func main() {
	// Connect to database
	db, err := sql.Open("postgres", "postgresql://neondb_owner:***REMOVED-ROTATE***@ep-fragrant-bread-aqz5rywh-pooler.c-8.us-east-1.aws.neon.tech/neondb?sslmode=require&search_path=notification,public")
	if err != nil {
		log.Fatal(err)
	}
	defer db.Close()

	// Check inbox_messages table structure
	rows, err := db.Query(`
		SELECT column_name, data_type, is_nullable
		FROM information_schema.columns
		WHERE table_schema = 'notification' AND table_name = 'inbox_messages'
		ORDER BY ordinal_position
	`)
	if err != nil {
		log.Fatal(err)
	}
	defer rows.Close()

	fmt.Println("Columns in notification.inbox_messages:")
	for rows.Next() {
		var name, dataType, nullable string
		if err := rows.Scan(&name, &dataType, &nullable); err != nil {
			log.Fatal(err)
		}
		fmt.Printf("  %s: %s (nullable: %s)\n", name, dataType, nullable)
	}

	// Check events table structure
	rows2, err := db.Query(`
		SELECT column_name, data_type, is_nullable
		FROM information_schema.columns
		WHERE table_schema = 'notification' AND table_name = 'events'
		ORDER BY ordinal_position
	`)
	if err != nil {
		log.Fatal(err)
	}
	defer rows2.Close()

	fmt.Println("\nColumns in notification.events:")
	for rows2.Next() {
		var name, dataType, nullable string
		if err := rows2.Scan(&name, &dataType, &nullable); err != nil {
			log.Fatal(err)
		}
		fmt.Printf("  %s: %s (nullable: %s)\n", name, dataType, nullable)
	}

	// Check outbox_messages table structure
	rows3, err := db.Query(`
		SELECT column_name, data_type, is_nullable
		FROM information_schema.columns
		WHERE table_schema = 'notification' AND table_name = 'outbox_messages'
		ORDER BY ordinal_position
	`)
	if err != nil {
		log.Fatal(err)
	}
	defer rows3.Close()

	fmt.Println("\nColumns in notification.outbox_messages:")
	for rows3.Next() {
		var name, dataType, nullable string
		if err := rows3.Scan(&name, &dataType, &nullable); err != nil {
			log.Fatal(err)
		}
		fmt.Printf("  %s: %s (nullable: %s)\n", name, dataType, nullable)
	}
}
