Every time you add a new API endpoint, run this command in your project root to update the docs:
swag init -g cmd/api/main.go

# Ensure everything is synchronized
go mod tidy

# Start the API
go run cmd/api/main.go

go fmt ./...


----------------------------------------------------------


cd services/notification-service

# 1. Check strict structural compilation flags
go build ./...

# 2. Check alignment anomalies or syntax issues
go vet ./...

# 3. Clean up the internal dependency module trees
go mod tidy

# 4. Enumerate target entity imports to confirm zero omissions
go list -f '{{.Imports}}' ./internal/domain/entities/...


----------------------------------------------------------

# 2. Run this specific test file with the verbose (-v) flag to see each test step
go test -v ./test/unit/template_renderer_test.go

If you want Go to automatically scan your entire service directory structure, locate every test file, and run them all at once to make sure nothing else is broken, use this command instead:
go test -v ./...