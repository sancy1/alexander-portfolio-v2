package main

import (
	"database/sql"
	"fmt"
	"log"

	_ "github.com/lib/pq"
)

func main() {
	// Connect to database
	db, err := sql.Open("postgres", "postgresql://neondb_owner:***REMOVED-ROTATE***@ep-fragrant-bread-aqz5rywh.c-8.us-east-1.aws.neon.tech/neondb?sslmode=require&search_path=notification,public")
	if err != nil {
		log.Fatal(err)
	}
	defer db.Close()

	// Create routing configuration for landing-page-service test events
	// This handles the test notification events emitted by the admin endpoint
	insertQuery := `
		INSERT INTO notification.event_routing_config (
			source_service, event_type, event_version, notification_type, priority,
			title_template, message_template, short_message_template,
			action_template, metadata_mapping, condition_expression,
			rate_limit_per_user, rate_limit_per_service, delivery_channels,
			require_confirmation, default_expires_days, default_auto_delete_days,
			is_active, is_deprecated, description, example_payload, created_by
		) VALUES (
			'landing-page-service', 'test.notification', '1.0', 'test_notification', 'normal',
			'Test Notification', 'Test notification from landing-page-service: {{.payload.message}}',
			'Test notification received',
			'{}', '{}', NULL,
			0, 0, '["in_app"]',
			false, 30, 90,
			true, false, 'Test notification events from landing-page-service admin endpoint', '{"message": "Test notification", "testId": "uuid", "emittedAt": "timestamp"}', 'system'
		)
		ON CONFLICT (source_service, event_type, event_version) DO NOTHING
	`

	_, err = db.Exec(insertQuery)
	if err != nil {
		log.Printf("Error inserting routing config: %v", err)
	} else {
		fmt.Println("✓ Created routing configuration for landing-page-service test.notification events")
	}

	// Create routing configuration for landing-page-service content events
	// This handles content-related events that might be emitted
	insertQuery2 := `
		INSERT INTO notification.event_routing_config (
			source_service, event_type, event_version, notification_type, priority,
			title_template, message_template, short_message_template,
			action_template, metadata_mapping, condition_expression,
			rate_limit_per_user, rate_limit_per_service, delivery_channels,
			require_confirmation, default_expires_days, default_auto_delete_days,
			is_active, is_deprecated, description, example_payload, created_by
		) VALUES (
			'landing-page-service', 'landing.test.notification', '1.0', 'test_notification', 'normal',
			'Test Notification', 'Test notification from landing-page-service: {{.payload.message}}',
			'Test notification received',
			'{}', '{}', NULL,
			0, 0, '["in_app"]',
			false, 30, 90,
			true, false, 'Test notification events from landing-page-service admin endpoint', '{"message": "Test notification", "testId": "uuid", "emittedAt": "timestamp"}', 'system'
		)
		ON CONFLICT (source_service, event_type, event_version) DO NOTHING
	`

	_, err = db.Exec(insertQuery2)
	if err != nil {
		log.Printf("Error inserting routing config: %v", err)
	} else {
		fmt.Println("✓ Created routing configuration for landing-page-service landing.test.notification events")
	}

	// Create routing configuration for landing-page-service content events
	insertQuery3 := `
		INSERT INTO notification.event_routing_config (
			source_service, event_type, event_version, notification_type, priority,
			title_template, message_template, short_message_template,
			action_template, metadata_mapping, condition_expression,
			rate_limit_per_user, rate_limit_per_service, delivery_channels,
			require_confirmation, default_expires_days, default_auto_delete_days,
			is_active, is_deprecated, description, example_payload, created_by
		) VALUES (
			'landing-page-service', 'content.updated', '1.0', 'content_update', 'normal',
			'Content Updated', 'Landing page content has been updated',
			'Content updated',
			'{}', '{}', NULL,
			0, 0, '["in_app"]',
			false, 30, 90,
			true, false, 'Content update events from landing-page-service', '{"section": "intro", "updatedAt": "timestamp"}', 'system'
		)
		ON CONFLICT (source_service, event_type, event_version) DO NOTHING
	`

	_, err = db.Exec(insertQuery3)
	if err != nil {
		log.Printf("Error inserting routing config: %v", err)
	} else {
		fmt.Println("✓ Created routing configuration for landing-page-service content.updated events")
	}

	// Create routing configuration for landing-page-service media events
	insertQuery4 := `
		INSERT INTO notification.event_routing_config (
			source_service, event_type, event_version, notification_type, priority,
			title_template, message_template, short_message_template,
			action_template, metadata_mapping, condition_expression,
			rate_limit_per_user, rate_limit_per_service, delivery_channels,
			require_confirmation, default_expires_days, default_auto_delete_days,
			is_active, is_deprecated, description, example_payload, created_by
		) VALUES (
			'landing-page-service', 'media.uploaded', '1.0', 'media_update', 'normal',
			'Media Uploaded', 'New media has been uploaded to the landing page',
			'Media uploaded',
			'{}', '{}', NULL,
			0, 0, '["in_app"]',
			false, 30, 90,
			true, false, 'Media upload events from landing-page-service', '{"mediaType": "image", "fileName": "example.jpg"}', 'system'
		)
		ON CONFLICT (source_service, event_type, event_version) DO NOTHING
	`

	_, err = db.Exec(insertQuery4)
	if err != nil {
		log.Printf("Error inserting routing config: %v", err)
	} else {
		fmt.Println("✓ Created routing configuration for landing-page-service media.uploaded events")
	}

	// Verify the insertions
	rows, err := db.Query(`
		SELECT id, source_service, event_type, event_version, notification_type, priority, is_active
		FROM notification.event_routing_config
		WHERE source_service = 'landing-page-service'
		ORDER BY event_type
	`)
	if err != nil {
		log.Fatal(err)
	}
	defer rows.Close()

	fmt.Println("\nRouting configurations for landing-page-service:")
	fmt.Println("==========================================")
	count := 0
	for rows.Next() {
		var id int
		var sourceService, eventType, eventVersion, notificationType, priority string
		var isActive bool
		
		if err := rows.Scan(&id, &sourceService, &eventType, &eventVersion, &notificationType, &priority, &isActive); err != nil {
			log.Fatal(err)
		}
		
		fmt.Printf("ID: %d\n", id)
		fmt.Printf("  Source Service: %s\n", sourceService)
		fmt.Printf("  Event Type: %s\n", eventType)
		fmt.Printf("  Event Version: %s\n", eventVersion)
		fmt.Printf("  Notification Type: %s\n", notificationType)
		fmt.Printf("  Priority: %s\n", priority)
		fmt.Printf("  Is Active: %v\n", isActive)
		fmt.Println()
		count++
	}
	
	if count == 0 {
		fmt.Println("No routing configurations found for landing-page-service")
	} else {
		fmt.Printf("Total routing configurations: %d\n", count)
	}
}
