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

	// Add unique constraint on event_id
	_, err = db.Exec(`
		ALTER TABLE notification.events 
		ADD CONSTRAINT uq_events_event_id UNIQUE (event_id)
	`)
	if err != nil {
		log.Fatalf("Failed to add unique constraint: %v", err)
	}

	fmt.Println("Unique constraint added successfully")

	// Verify the constraint was added
	rows, err := db.Query(`
		SELECT conname, pg_get_constraintdef(oid)
		FROM pg_constraint
		WHERE conrelid = 'notification.events'::regclass
	`)
	if err != nil {
		log.Fatal(err)
	}
	defer rows.Close()

	fmt.Println("\nConstraints on notification.events:")
	for rows.Next() {
		var name, def string
		if err := rows.Scan(&name, &def); err != nil {
			log.Fatal(err)
		}
		fmt.Printf("  %s: %s\n", name, def)
	}
}
