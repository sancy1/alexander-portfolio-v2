# Test script for event emission from landing-page-service to notification-service
# This script tests the complete flow: content update -> outbox -> notification-service -> notification

$ErrorActionPreference = "Stop"

# Configuration
$LANDING_URL = "http://localhost:5287"
$NOTIFICATION_URL = "http://localhost:8081"
$TOKEN = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJodHRwOi8vc2NoZW1hcy54bWxzb2FwLm9yZy93cy8yMDA1LzA1L2lkZW50aXR5L2NsYWltcy9uYW1laWRlbnRpZmllciI6IjExYWRhYmNkLTY2NGYtNGMwOC05NGYyLTQwMGI2MDNkNGJlZiIsImh0dHA6Ly9zY2hlbWFzLnhtbHNvYXAub3JnL3dzLzIwMDUvMDUvaWRlbnRpdHkvY2xhaW1zL25hbWUiOiJhbGV4YW5kZXJfbmV3IiwiaHR0cDovL3NjaGVtYXMueG1sc29hcC5vcmcvd3MvMjAwNS8wNS9pZGVudGl0eS9jbGFpbXMvZW1haWxhZGRyZXNzIjoiYWxleGFuZGVyLnMuY3lyaWxAZ21haWwuY29tIiwiaHR0cDovL3NjaGVtYXMubWljcm9zb2Z0LmNvbS93cy8yMDA4LzA2L2lkZW50aXR5L2NsYWltcy9yb2xlIjoiQWRtaW4iLCJ0eXBlIjoiYWRtaW4iLCJleHAiOjE3OTU3NTY5MTIsImlzcyI6ImF1dGgtc2VydmljZSIsImF1ZCI6InBvcnRmb2xpby1hcGkifQ.N70jrN4pecNNplRLAJUgX-7urNzGi1QJcYlj7hw44Jk"

Write-Host "🧪 Starting Event Emission Test" -ForegroundColor Cyan
Write-Host "================================" -ForegroundColor Cyan

# Step 1: Test content update
Write-Host "`n📝 Step 1: Updating intro content..." -ForegroundColor Yellow

$introContent = @{
    headline = "Test Update - $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    subheadline = "Testing event emission from landing-page-service"
    ctaText = "Click Me"
    ctaLink = "/test"
} | ConvertTo-Json

try {
    $response = Invoke-RestMethod -Uri "$LANDING_URL/api/v1/content/intro" `
        -Method PUT `
        -Headers @{
            "Authorization" = "Bearer $TOKEN"
            "Content-Type" = "application/json"
        } `
        -Body $introContent
    
    Write-Host "✅ Content update successful!" -ForegroundColor Green
    Write-Host "Response: $($response | ConvertTo-Json -Depth 3)" -ForegroundColor Gray
} catch {
    Write-Host "❌ Content update failed: $($_.Exception.Message)" -ForegroundColor Red
    if ($_.Exception.Response) {
        $reader = New-Object System.IO.StreamReader($_.Exception.Response.GetResponseStream())
        $responseBody = $reader.ReadToEnd()
        Write-Host "Response: $responseBody" -ForegroundColor Red
    }
    exit 1
}

# Step 2: Wait for polling
Write-Host "`n⏳ Step 2: Waiting 12 seconds for notification-service to poll..." -ForegroundColor Yellow
Start-Sleep -Seconds 12

# Step 3: Check events
Write-Host "`n📨 Step 3: Checking events from landing-page-service..." -ForegroundColor Yellow

try {
    $events = Invoke-RestMethod -Uri "$NOTIFICATION_URL/api/v1/events?sourceService=landing-page-service" `
        -Headers @{
            "Authorization" = "Bearer $TOKEN"
        }
    
    Write-Host "✅ Events retrieved successfully!" -ForegroundColor Green
    Write-Host "Total events: $($events.events.Count)" -ForegroundColor Cyan
    
    if ($events.events.Count -gt 0) {
        $latestEvent = $events.events[0]
        Write-Host "`nLatest event:" -ForegroundColor Cyan
        Write-Host "  Event Type: $($latestEvent.eventType)" -ForegroundColor White
        Write-Host "  Source Service: $($latestEvent.sourceService)" -ForegroundColor White
        Write-Host "  Created At: $($latestEvent.createdAt)" -ForegroundColor White
        Write-Host "  Payload: $($latestEvent.payload | ConvertTo-Json -Depth 3)" -ForegroundColor Gray
    } else {
        Write-Host "⚠️  No events found yet. This might mean:" -ForegroundColor Yellow
        Write-Host "   - Notification-service hasn't polled yet (wait longer)" -ForegroundColor Yellow
        Write-Host "   - Landing-page-service didn't emit the event" -ForegroundColor Yellow
        Write-Host "   - Check service logs for errors" -ForegroundColor Yellow
    }
} catch {
    Write-Host "❌ Failed to retrieve events: $($_.Exception.Message)" -ForegroundColor Red
}

# Step 4: Check notifications
Write-Host "`n🔔 Step 4: Checking notifications..." -ForegroundColor Yellow

try {
    $notifications = Invoke-RestMethod -Uri "$NOTIFICATION_URL/api/v1/notifications" `
        -Headers @{
            "Authorization" = "Bearer $TOKEN"
        }
    
    Write-Host "✅ Notifications retrieved successfully!" -ForegroundColor Green
    Write-Host "Total notifications: $($notifications.notifications.Count)" -ForegroundColor Cyan
    
    if ($notifications.notifications.Count -gt 0) {
        $latestNotification = $notifications.notifications[0]
        Write-Host "`nLatest notification:" -ForegroundColor Cyan
        Write-Host "  Type: $($latestNotification.type)" -ForegroundColor White
        Write-Host "  Title: $($latestNotification.title)" -ForegroundColor White
        Write-Host "  Message: $($latestNotification.message)" -ForegroundColor White
        Write-Host "  Priority: $($latestNotification.priority)" -ForegroundColor White
        Write-Host "  Is Read: $($latestNotification.isRead)" -ForegroundColor White
        Write-Host "  Created At: $($latestNotification.createdAt)" -ForegroundColor White
    } else {
        Write-Host "⚠️  No notifications found yet." -ForegroundColor Yellow
    }
} catch {
    Write-Host "❌ Failed to retrieve notifications: $($_.Exception.Message)" -ForegroundColor Red
}

# Step 5: Test media upload (optional)
Write-Host "`n📤 Step 5: Testing media upload event..." -ForegroundColor Yellow
Write-Host "(Skipping media upload test - requires actual file)" -ForegroundColor Gray

Write-Host "`n================================" -ForegroundColor Cyan
Write-Host "✅ Test complete!" -ForegroundColor Green
Write-Host "================================" -ForegroundColor Cyan
Write-Host "`nNext steps:" -ForegroundColor Cyan
Write-Host "1. Check landing-page-service logs for any errors" -ForegroundColor White
Write-Host "2. Check notification-service logs for polling activity" -ForegroundColor White
Write-Host "3. Verify outbox table has pending messages:" -ForegroundColor White
Write-Host "   SELECT * FROM landing_page.outbox_messages WHERE processed_at IS NULL" -ForegroundColor Gray
