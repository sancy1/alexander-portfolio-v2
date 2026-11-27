package main

import (
	"fmt"
	"os"
	"strings"

	"github.com/joho/godotenv"
)

func main() {
	// Load environment variables
	_ = godotenv.Load()

	// Get database URL
	dbURL := os.Getenv("DATABASE_URL")
	if dbURL == "" {
		fmt.Println("DATABASE_URL not set")
		return
	}

	// Parse and display connection details (without password)
	fmt.Println("Database Connection Details:")
	fmt.Println("============================")

	// Extract host and port
	if strings.Contains(dbURL, "@") {
		parts := strings.Split(dbURL, "@")
		if len(parts) > 1 {
			hostPart := parts[1]
			if strings.Contains(hostPart, ":") {
				hostPort := strings.Split(hostPart, ":")
				if len(hostPort) > 0 {
					fmt.Printf("Host: %s\n", hostPort[0])
				}
				if len(hostPort) > 1 {
					port := strings.Split(hostPort[1], "/")[0]
					fmt.Printf("Port: %s\n", port)
				}
			}
		}
	}

	// Check for pooler indicators
	fmt.Println("\nPooler Indicators:")
	fmt.Println("==================")
	if strings.Contains(dbURL, "pooler") {
		fmt.Println("✓ Contains 'pooler' in URL")
	} else {
		fmt.Println("✗ No 'pooler' in URL")
	}

	if strings.Contains(dbURL, "6543") {
		fmt.Println("✓ Port 6543 detected (common pooler port)")
	} else {
		fmt.Println("✗ Port 6543 not detected")
	}

	if strings.Contains(dbURL, "5432") {
		fmt.Println("✓ Port 5432 detected (direct PostgreSQL)")
	} else {
		fmt.Println("✗ Port 5432 not detected")
	}

	if strings.Contains(dbURL, "neon.tech") {
		fmt.Println("✓ Neon.tech detected (uses pooler)")
	} else {
		fmt.Println("✗ Neon.tech not detected")
	}

	// Check for SSL mode
	if strings.Contains(dbURL, "sslmode=require") {
		fmt.Println("✓ SSL mode: require")
	} else if strings.Contains(dbURL, "sslmode=disable") {
		fmt.Println("✓ SSL mode: disable")
	} else {
		fmt.Println("? SSL mode: not specified")
	}

	// Check for search_path
	if strings.Contains(dbURL, "search_path=") {
		fmt.Println("✓ search_path parameter present")
	} else {
		fmt.Println("✗ search_path parameter not present")
	}

	// Check for prepareThreshold (should be removed)
	if strings.Contains(dbURL, "prepareThreshold=") {
		fmt.Println("⚠ prepareThreshold parameter present (JDBC setting, should be removed)")
	} else {
		fmt.Println("✓ No prepareThreshold parameter (correct for lib/pq)")
	}

	fmt.Println("\nFull DSN (password redacted):")
	// Redact password for security
	redacted := dbURL
	if strings.Contains(redacted, "://") {
		parts := strings.Split(redacted, "://")
		if len(parts) > 1 {
			credPart := parts[1]
			if strings.Contains(credPart, "@") {
				credParts := strings.Split(credPart, "@")
				if len(credParts) > 0 {
					userPass := strings.Split(credParts[0], ":")
					if len(userPass) > 1 {
						redacted = parts[0] + "://" + userPass[0] + ":***@" + credParts[1]
					}
				}
			}
		}
	}
	fmt.Println(redacted)
}
