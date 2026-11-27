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

	// Check inbox table
	var inboxCount int
	err = db.QueryRow("SELECT COUNT(*) FROM notification.inbox").Scan(&inboxCount)
	if err != nil {
		log.Printf("Error checking inbox table: %v", err)
	} else {
		fmt.Printf("Inbox table count: %d\n", inboxCount)
	}

	// Check events table again
	var eventsCount int
	err = db.QueryRow("SELECT COUNT(*) FROM notification.events").Scan(&eventsCount)
	if err != nil {
		log.Printf("Error checking events table: %v", err)
	} else {
		fmt.Printf("Events table count: %d\n", eventsCount)
	}

	// Check if there are any tables with 'event' in the name
	rows, err := db.Query(`
		SELECT table_schema, table_name 
		FROM information_schema.tables 
		WHERE table_name LIKE '%event%' OR table_name LIKE '%inbox%'
		ORDER BY table_schema, table_name
	`)
	if err != nil {
		log.Fatal(err)
	}
	defer rows.Close()

	fmt.Println("\nTables with 'event' or 'inbox' in name:")
	for rows.Next() {
		var schema, table string
		if err := rows.Scan(&schema, &table); err != nil {
			log.Fatal(err)
		}
		fmt.Printf("  %s.%s\n", schema, table)
	}
}
