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

	// Check constraints on events table
	rows, err := db.Query(`
		SELECT conname, pg_get_constraintdef(oid)
		FROM pg_constraint
		WHERE conrelid = 'notification.events'::regclass
	`)
	if err != nil {
		log.Fatal(err)
	}
	defer rows.Close()

	fmt.Println("Constraints on notification.events:")
	for rows.Next() {
		var name, def string
		if err := rows.Scan(&name, &def); err != nil {
			log.Fatal(err)
		}
		fmt.Printf("  %s: %s\n", name, def)
	}

	// Check indexes
	rows2, err := db.Query(`
		SELECT indexname, indexdef
		FROM pg_indexes
		WHERE schemaname = 'notification' AND tablename = 'events'
	`)
	if err != nil {
		log.Fatal(err)
	}
	defer rows2.Close()

	fmt.Println("\nIndexes on notification.events:")
	for rows2.Next() {
		var name, def string
		if err := rows2.Scan(&name, &def); err != nil {
			log.Fatal(err)
		}
		fmt.Printf("  %s: %s\n", name, def)
	}
}
