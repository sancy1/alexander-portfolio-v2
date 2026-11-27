# Notification Service API Documentation

## Base URL
- **Development**: `http://localhost:8081`
- **Production**: `https://notification-service.yourdomain.com`

## Authentication

### JWT Authentication (User-facing endpoints)
Most endpoints require JWT authentication via Bearer token:
```
Authorization: Bearer <JWT_TOKEN>
```

### API Key Authentication (Inter-service endpoints)
Outbox endpoints require API key authentication:
```
X-Api-Key: <INTER_SERVICE_API_KEY>
```

---

## Table of Contents
1. [Health & Status](#health--status)
2. [Notifications](#notifications)
3. [Preferences](#preferences)
4. [Devices](#devices)
5. [Admin Analytics](#admin-analytics)
6. [Events](#events)
7. [Outbox (Inter-service)](#outbox-inter-service)
8. [WebSocket](#websocket)

---

## Health & Status

### GET /health
Health check endpoint.

**Request:**
```http
GET /health HTTP/1.1
Host: localhost:8081
```

**Response:**
```json
{
  "status": "healthy",
  "timestamp": "2026-11-24T11:45:00Z",
  "version": "1.0.0"
}
```

**Postman:** No authentication required

---

### GET /ready
Readiness check endpoint.

**Request:**
```http
GET /ready HTTP/1.1
Host: localhost:8081
```

**Response:**
```json
{
  "status": "ready",
  "checks": {
    "database": "healthy",
    "redis": "healthy"
  }
}
```

**Postman:** No authentication required

---

### GET /metrics
Prometheus metrics endpoint.

**Request:**
```http
GET /metrics HTTP/1.1
Host: localhost:8081
```

**Response:** Prometheus format metrics

**Postman:** No authentication required

---

## Notifications

### GET /api/v1/notifications
Get paginated list of notifications for the authenticated user.

**Authentication:** JWT Required

**Query Parameters:**
- `page` (int, default: 1) - Page number
- `pageSize` (int, default: 20, max: 100) - Items per page

**Request:**
```http
GET /api/v1/notifications?page=1&pageSize=20 HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "data": [
    {
      "id": "b4c26a86-806a-4dce-a3c8-16a910eff61a",
      "user_id": "11adabcd-664f-4c08-94f2-400b603d4bef",
      "user_type": "admin",
      "source_service": "auth-service",
      "event_type": "admin.loggedin",
      "notification_type": "security_alert",
      "title": "New sign-in detected",
      "message": "Sign-in from ::1 on 2026-09-04 19:24:04",
      "priority": "normal",
      "is_read": false,
      "is_archived": false,
      "is_deleted": false,
      "created_at": "2026-09-04T19:24:15.2559760Z"
    }
  ],
  "total": 42,
  "page": 1,
  "pageSize": 20,
  "totalPages": 3
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/notifications?page=1&pageSize=20`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### GET /api/v1/notifications/unread-count
Get unread notification count.

**Authentication:** JWT Required

**Request:**
```http
GET /api/v1/notifications/unread-count HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "unread_count": 5
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/notifications/unread-count`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### GET /api/v1/notifications/{id}
Get a specific notification by ID.

**Authentication:** JWT Required

**Path Parameters:**
- `id` (uuid) - Notification ID

**Request:**
```http
GET /api/v1/notifications/b4c26a86-806a-4dce-a3c8-16a910eff61a HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "id": "b4c26a86-806a-4dce-a3c8-16a910eff61a",
  "user_id": "11adabcd-664f-4c08-94f2-400b603d4bef",
  "title": "New sign-in detected",
  "message": "Sign-in from ::1 on 2026-09-04 19:24:04",
  "is_read": false,
  "created_at": "2026-09-04T19:24:15.2559760Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/notifications/{{notification_id}}`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### PATCH /api/v1/notifications/{id}/read
Mark a notification as read.

**Authentication:** JWT Required

**Path Parameters:**
- `id` (uuid) - Notification ID

**Request:**
```http
PATCH /api/v1/notifications/b4c26a86-806a-4dce-a3c8-16a910eff61a/read HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Notification marked as read"
}
```

**Postman:**
- Method: PATCH
- URL: `{{base_url}}/api/v1/notifications/{{notification_id}}/read`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### PATCH /api/v1/notifications/{id}/unread
Mark a notification as unread.

**Authentication:** JWT Required

**Path Parameters:**
- `id` (uuid) - Notification ID

**Request:**
```http
PATCH /api/v1/notifications/b4c26a86-806a-4dce-a3c8-16a910eff61a/unread HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Notification marked as unread"
}
```

**Postman:**
- Method: PATCH
- URL: `{{base_url}}/api/v1/notifications/{{notification_id}}/unread`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### PATCH /api/v1/notifications/{id}/archive
Archive a notification.

**Authentication:** JWT Required

**Path Parameters:**
- `id` (uuid) - Notification ID

**Request:**
```http
PATCH /api/v1/notifications/b4c26a86-806a-4dce-a3c8-16a910eff61a/archive HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Notification archived"
}
```

**Postman:**
- Method: PATCH
- URL: `{{base_url}}/api/v1/notifications/{{notification_id}}/archive`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### PATCH /api/v1/notifications/{id}/restore
Restore an archived notification.

**Authentication:** JWT Required

**Path Parameters:**
- `id` (uuid) - Notification ID

**Request:**
```http
PATCH /api/v1/notifications/b4c26a86-806a-4dce-a3c8-16a910eff61a/restore HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Notification restored from archive"
}
```

**Postman:**
- Method: PATCH
- URL: `{{base_url}}/api/v1/notifications/{{notification_id}}/restore`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### DELETE /api/v1/notifications/{id}
Delete (soft delete) a notification.

**Authentication:** JWT Required

**Path Parameters:**
- `id` (uuid) - Notification ID

**Request:**
```http
DELETE /api/v1/notifications/b4c26a86-806a-4dce-a3c8-16a910eff61a HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Notification deleted"
}
```

**Postman:**
- Method: DELETE
- URL: `{{base_url}}/api/v1/notifications/{{notification_id}}`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### POST /api/v1/notifications/{id}/dismiss
Dismiss a notification.

**Authentication:** JWT Required

**Path Parameters:**
- `id` (uuid) - Notification ID

**Request:**
```http
POST /api/v1/notifications/b4c26a86-806a-4dce-a3c8-16a910eff61a/dismiss HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Notification dismissed"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/notifications/{{notification_id}}/dismiss`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### POST /api/v1/notifications/{id}/flag
Flag a notification for follow-up.

**Authentication:** JWT Required

**Path Parameters:**
- `id` (uuid) - Notification ID

**Request:**
```http
POST /api/v1/notifications/b4c26a86-806a-4dce-a3c8-16a910eff61a/flag HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Notification flagged for follow-up"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/notifications/{{notification_id}}/flag`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### POST /api/v1/notifications/{id}/pin
Pin a notification to the top.

**Authentication:** JWT Required

**Path Parameters:**
- `id` (uuid) - Notification ID

**Request:**
```http
POST /api/v1/notifications/b4c26a86-806a-4dce-a3c8-16a910eff61a/pin HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Notification pinned to top"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/notifications/{{notification_id}}/pin`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### POST /api/v1/notifications/bulk-read
Mark multiple notifications as read.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "ids": [
    "b4c26a86-806a-4dce-a3c8-16a910eff61a",
    "8b8e24de-cd92-4eba-9798-69a393a99885"
  ]
}
```

**Request:**
```http
POST /api/v1/notifications/bulk-read HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "ids": [
    "b4c26a86-806a-4dce-a3c8-16a910eff61a",
    "8b8e24de-cd92-4eba-9798-69a393a99885"
  ]
}
```

**Response:**
```json
{
  "message": "Notifications marked as read"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/notifications/bulk-read`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with `ids` array

---

### DELETE /api/v1/notifications/bulk-delete
Delete multiple notifications.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "ids": [
    "b4c26a86-806a-4dce-a3c8-16a910eff61a",
    "8b8e24de-cd92-4eba-9798-69a393a99885"
  ]
}
```

**Request:**
```http
DELETE /api/v1/notifications/bulk-delete HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "ids": [
    "b4c26a86-806a-4dce-a3c8-16a910eff61a",
    "8b8e24de-cd92-4eba-9798-69a393a99885"
  ]
}
```

**Response:**
```json
{
  "message": "Notifications deleted"
}
```

**Postman:**
- Method: DELETE
- URL: `{{base_url}}/api/v1/notifications/bulk-delete`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with `ids` array

---

## Preferences

### GET /api/v1/preferences
Get user notification preferences.

**Authentication:** JWT Required

**Request:**
```http
GET /api/v1/preferences HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "id": "pref-123",
  "user_id": "11adabcd-664f-4c08-94f2-400b603d4bef",
  "user_type": "admin",
  "in_app_enabled": true,
  "email_enabled": true,
  "push_enabled": true,
  "sms_enabled": false,
  "webhook_enabled": false,
  "muted_services": [],
  "muted_notification_types": [],
  "muted_priorities": [],
  "quiet_hours_enabled": false,
  "digest_enabled": false,
  "auto_delete_enabled": true,
  "auto_delete_days": 90
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/preferences`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### PUT /api/v1/preferences
Update all notification preferences.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "in_app_enabled": true,
  "email_enabled": true,
  "push_enabled": false,
  "muted_services": ["auth-service"],
  "quiet_hours_enabled": true,
  "quiet_hours_start": "22:00:00",
  "quiet_hours_end": "08:00:00",
  "quiet_hours_timezone": "UTC"
}
```

**Request:**
```http
PUT /api/v1/preferences HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "in_app_enabled": true,
  "email_enabled": true,
  "push_enabled": false,
  "muted_services": ["auth-service"],
  "quiet_hours_enabled": true,
  "quiet_hours_start": "22:00:00",
  "quiet_hours_end": "08:00:00",
  "quiet_hours_timezone": "UTC"
}
```

**Response:**
```json
{
  "id": "pref-123",
  "user_id": "11adabcd-664f-4c08-94f2-400b603d4bef",
  "in_app_enabled": true,
  "email_enabled": true,
  "push_enabled": false,
  "muted_services": ["auth-service"],
  "quiet_hours_enabled": true
}
```

**Postman:**
- Method: PUT
- URL: `{{base_url}}/api/v1/preferences`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with preference fields

---

### PATCH /api/v1/preferences/mute/service
Mute notifications from a specific service.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "service": "auth-service"
}
```

**Request:**
```http
PATCH /api/v1/preferences/mute/service HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "service": "auth-service"
}
```

**Response:**
```json
{
  "message": "Service muted",
  "service": "auth-service"
}
```

**Postman:**
- Method: PATCH
- URL: `{{base_url}}/api/v1/preferences/mute/service`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with `service` field

---

### PATCH /api/v1/preferences/unmute/service
Unmute notifications from a specific service.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "service": "auth-service"
}
```

**Request:**
```http
PATCH /api/v1/preferences/unmute/service HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "service": "auth-service"
}
```

**Response:**
```json
{
  "message": "Service unmuted",
  "service": "auth-service"
}
```

**Postman:**
- Method: PATCH
- URL: `{{base_url}}/api/v1/preferences/unmute/service`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with `service` field

---

### PATCH /api/v1/preferences/mute/type
Mute a specific notification type.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "notificationType": "security_alert"
}
```

**Request:**
```http
PATCH /api/v1/preferences/mute/type HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "notificationType": "security_alert"
}
```

**Response:**
```json
{
  "message": "Notification type muted",
  "type": "security_alert"
}
```

**Postman:**
- Method: PATCH
- URL: `{{base_url}}/api/v1/preferences/mute/type`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with `notificationType` field

---

### PATCH /api/v1/preferences/quiet-hours
Update quiet hours settings.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "enabled": true,
  "start": "22:00:00",
  "end": "08:00:00",
  "timezone": "UTC"
}
```

**Request:**
```http
PATCH /api/v1/preferences/quiet-hours HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "enabled": true,
  "start": "22:00:00",
  "end": "08:00:00",
  "timezone": "UTC"
}
```

**Response:**
```json
{
  "message": "Quiet hours updated",
  "quiet_hours_enabled": true,
  "quiet_hours_start": "22:00:00",
  "quiet_hours_end": "08:00:00",
  "timezone": "UTC"
}
```

**Postman:**
- Method: PATCH
- URL: `{{base_url}}/api/v1/preferences/quiet-hours`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with quiet hours fields

---

### PATCH /api/v1/preferences/digest
Update digest settings.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "enabled": true,
  "frequency": "daily",
  "time": "09:00:00"
}
```

**Request:**
```http
PATCH /api/v1/preferences/digest HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "enabled": true,
  "frequency": "daily",
  "time": "09:00:00"
}
```

**Response:**
```json
{
  "message": "Digest settings updated",
  "digest_enabled": true,
  "digest_frequency": "daily",
  "digest_time": "09:00:00"
}
```

**Postman:**
- Method: PATCH
- URL: `{{base_url}}/api/v1/preferences/digest`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with digest fields

---

## Devices

### POST /api/v1/devices/register
Register a new device for push notifications.

**Authentication:** JWT Required

**Request Body:**
```json
{
  "device_id": "device-123",
  "device_type": "ios",
  "push_token": "apns_token_here",
  "device_name": "iPhone 15"
}
```

**Request:**
```http
POST /api/v1/devices/register HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "device_id": "device-123",
  "device_type": "ios",
  "push_token": "apns_token_here",
  "device_name": "iPhone 15"
}
```

**Response:**
```json
{
  "id": "device-uuid",
  "device_id": "device-123",
  "device_type": "ios",
  "is_active": true,
  "created_at": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/devices/register`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with device details

---

### GET /api/v1/devices
Get user's registered devices.

**Authentication:** JWT Required

**Request:**
```http
GET /api/v1/devices HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
[
  {
    "id": "device-uuid",
    "device_id": "device-123",
    "device_type": "ios",
    "device_name": "iPhone 15",
    "is_active": true,
    "last_active_at": "2026-11-24T11:45:00Z"
  }
]
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/devices`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### DELETE /api/v1/devices/{device_id}
Unregister a device.

**Authentication:** JWT Required

**Path Parameters:**
- `device_id` (string) - Device ID

**Request:**
```http
DELETE /api/v1/devices/device-123 HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Device unregistered"
}
```

**Postman:**
- Method: DELETE
- URL: `{{base_url}}/api/v1/devices/{{device_id}}`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### PATCH /api/v1/devices/{device_id}/last-active
Update device last active timestamp.

**Authentication:** JWT Required

**Path Parameters:**
- `device_id` (string) - Device ID

**Request:**
```http
PATCH /api/v1/devices/device-123/last-active HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Device last active updated"
}
```

**Postman:**
- Method: PATCH
- URL: `{{base_url}}/api/v1/devices/{{device_id}}/last-active`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

## Admin Analytics

### GET /api/v1/admin/analytics/daily
Get daily analytics (Admin only).

**Authentication:** JWT Required (Admin role)

**Query Parameters:**
- `date` (string, optional) - Date in YYYY-MM-DD format
- `days` (int, optional) - Number of days to include

**Request:**
```http
GET /api/v1/admin/analytics/daily?days=7 HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "date": "2026-11-24",
  "total_sent": 150,
  "total_delivered": 145,
  "total_read": 120,
  "delivery_rate": 96.67,
  "read_rate": 82.76
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/admin/analytics/daily?days=7`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### GET /api/v1/admin/analytics/user/{user_id}
Get user-specific analytics (Admin only).

**Authentication:** JWT Required (Admin role)

**Path Parameters:**
- `user_id` (uuid) - User ID

**Request:**
```http
GET /api/v1/admin/analytics/user/11adabcd-664f-4c08-94f2-400b603d4bef HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "user_id": "11adabcd-664f-4c08-94f2-400b603d4bef",
  "total_notifications": 42,
  "unread_count": 5,
  "read_rate": 88.1,
  "last_notification_at": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/admin/analytics/user/{{user_id}}`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### GET /api/v1/admin/analytics/notification-types
Get notification type breakdown (Admin only).

**Authentication:** JWT Required (Admin role)

**Request:**
```http
GET /api/v1/admin/analytics/notification-types HTTP/1.1
Host: localhost:8081
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "security_alert": 25,
  "system_update": 15,
  "user_action": 10
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/admin/analytics/notification-types`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

## Events

### POST /api/v1/events/ingest
Ingest an event envelope (for testing or direct event submission).

**Authentication:** None required

**Request Body:**
```json
{
  "eventId": "evt-123",
  "eventType": "admin.loggedin",
  "sourceService": "auth-service",
  "timestamp": "2026-11-24T11:45:00Z",
  "version": "1.0",
  "userId": "11adabcd-664f-4c08-94f2-400b603d4bef",
  "userType": "admin",
  "payload": {
    "email": "admin@example.com",
    "loginTime": "2026-11-24T11:45:00Z"
  }
}
```

**Request:**
```http
POST /api/v1/events/ingest HTTP/1.1
Host: localhost:8081
Content-Type: application/json

{
  "eventId": "evt-123",
  "eventType": "admin.loggedin",
  "sourceService": "auth-service",
  "timestamp": "2026-11-24T11:45:00Z",
  "version": "1.0",
  "userId": "11adabcd-664f-4c08-94f2-400b603d4bef",
  "userType": "admin",
  "payload": {
    "email": "admin@example.com",
    "loginTime": "2026-11-24T11:45:00Z"
  }
}
```

**Response:**
```json
{
  "status": "accepted",
  "eventId": "evt-123"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/events/ingest`
- Headers: `Content-Type: application/json`
- Body: raw JSON with event envelope

---

## Outbox (Inter-service)

### GET /api/v1/outbox/pending
Get pending outbox messages for a specific consumer.

**Authentication:** API Key Required

**Query Parameters:**
- `consumer` (string, required) - Consumer identifier (e.g., "landing-page-service")
- `limit` (int, optional, default: 20, max: 100) - Maximum messages to return

**Request:**
```http
GET /api/v1/outbox/pending?consumer=landing-page-service&limit=20 HTTP/1.1
Host: localhost:8081
X-Api-Key: <INTER_SERVICE_API_KEY>
```

**Response:**
```json
{
  "messages": [
    {
      "id": "caec898c-449c-495e-88f7-becceb481e0e",
      "eventType": "notification.created",
      "routingKey": "notification.created",
      "payload": "{\"data\": {...}, \"type\": \"notification\", \"userId\": \"...\"}",
      "createdAt": "2026-09-04T19:24:16.836Z"
    }
  ],
  "count": 1
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/outbox/pending?consumer=landing-page-service&limit=20`
- Headers: `X-Api-Key: {{inter_service_api_key}}`

---

### POST /api/v1/outbox/ack
Acknowledge processed outbox messages for a specific consumer.

**Authentication:** API Key Required

**Request Body:**
```json
{
  "consumer": "landing-page-service",
  "messageIds": [
    "caec898c-449c-495e-88f7-becceb481e0e",
    "51e2d90e-0565-4700-acde-8f7c00024d78"
  ]
}
```

**Request:**
```http
POST /api/v1/outbox/ack HTTP/1.1
Host: localhost:8081
X-Api-Key: <INTER_SERVICE_API_KEY>
Content-Type: application/json

{
  "consumer": "landing-page-service",
  "messageIds": [
    "caec898c-449c-495e-88f7-becceb481e0e",
    "51e2d90e-0565-4700-acde-8f7c00024d78"
  ]
}
```

**Response:**
```json
{
  "acknowledged": 2
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/outbox/ack`
- Headers: `X-Api-Key: {{inter_service_api_key}}`, `Content-Type: application/json`
- Body: raw JSON with `consumer` and `messageIds`

---

### GET /api/v1/outbox/status
Get processing status for a specific consumer.

**Authentication:** API Key Required

**Query Parameters:**
- `consumer` (string, required) - Consumer identifier

**Request:**
```http
GET /api/v1/outbox/status?consumer=landing-page-service HTTP/1.1
Host: localhost:8081
X-Api-Key: <INTER_SERVICE_API_KEY>
```

**Response:**
```json
{
  "consumer_id": "landing-page-service",
  "total_messages": 25,
  "processed_count": 20,
  "pending_count": 5,
  "error_count": 0,
  "last_processed_at": "2026-11-24T11:45:00Z",
  "last_created_at": "2026-11-24T11:40:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/outbox/status?consumer=landing-page-service`
- Headers: `X-Api-Key: {{inter_service_api_key}}`

---

## Event Relay (Inter-service)

### Overview
Notification-service acts as the central event hub. When it processes an event from another service (e.g., auth-service), it relays the original event into its own outbox so other consumers (landing-page-service, blog-service, ai-service) can read it.

### Relay Behavior
- **Trigger**: After successfully processing an event and creating a notification
- **Preserves**: Original eventId, eventType, sourceService, timestamp, payload
- **Adds**: `relayedBy: "notification-service"`, `relayedAt: <timestamp>`
- **Marks**: `is_relay: true` in outbox_messages table
- **Loop Guard**: Notification's own poller skips rows where `is_relay = true`

### Relay Payload Structure
```json
{
  "eventId": "original-event-id",
  "eventType": "auth.user.created",
  "sourceService": "auth-service",
  "timestamp": "2026-11-24T11:45:00Z",
  "version": "1.0",
  "userId": "user-uuid",
  "userType": "user",
  "payload": { ... },
  "relay": {
    "relayedBy": "notification-service",
    "relayedAt": "2026-11-24T11:45:01Z",
    "originalEventId": "original-event-id",
    "originalEventType": "auth.user.created",
    "originalSourceService": "auth-service"
  }
}
```

### Consumer Access
Other services can consume relayed events via the standard outbox endpoints:
- `GET /api/v1/outbox/pending?consumer=<service-name>`
- `POST /api/v1/outbox/ack`
- `GET /api/v1/outbox/status?consumer=<service-name>`

---

## Inter-Service Communication

### Landing Page Service Integration
Notification-service includes a background worker that polls landing-page-service's outbox for content-related events.

**Configuration:**
- `LANDING_SERVICE_URL` - URL of landing-page-service (default: `http://localhost:5287`)
- `InterService__ApiKey` - API key for inter-service authentication

**Polling Behavior:**
- Polls every 10 seconds
- Batch size: 20 messages per poll
- Uses consumer ID: `notification-service`
- Processes events through the same EventProcessor pipeline as auth events

**Event Flow:**
1. Landing-page-service emits content events to its outbox
2. Notification-service polls landing-page-service's `/api/v1/outbox/pending?consumer=notification-service`
3. Events are ingested into notification's inbox for idempotency
4. Events are processed through EventProcessor (routing, preferences, templates)
5. Notifications are created and relayed back to notification's outbox
6. Messages are acknowledged to landing-page-service via `/api/v1/outbox/ack`

**Supported Event Types:**
- `landing.content.updated` - Content updates
- `landing.content.created` - New content
- `landing.content.deleted` - Content deletion
- `landing.media.uploaded` - Media uploads
- `landing.config.updated` - Configuration changes

---

## WebSocket

### GET /ws
WebSocket connection for real-time notifications.

**Authentication:** JWT Required (via query parameter or header)

**Connection:**
```javascript
const ws = new WebSocket('ws://localhost:8081/ws?token={{jwt_token}}');

ws.onopen = () => {
  console.log('Connected to notification service');
};

ws.onmessage = (event) => {
  const data = JSON.parse(event.data);
  console.log('Received:', data);
};
```

**Message Types:**
- `notification` - New notification
- `notification_updated` - Notification state changed
- `notification_deleted` - Notification deleted
- `unread_count` - Unread count updated
- `bulk_notification_updated` - Bulk operation completed

**Postman:**
- Method: GET (WebSocket)
- URL: `ws://localhost:8081/ws?token={{jwt_token}}`
- Note: Postman supports WebSocket connections in newer versions

---

## Environment Variables for Postman

Create these variables in Postman:

```
base_url = http://localhost:8081
jwt_token = <your_jwt_token>
inter_service_api_key = <your_api_key>
notification_id = b4c26a86-806a-4dce-a3c8-16a910eff61a
user_id = 11adabcd-664f-4c08-94f2-400b603d4bef
device_id = device-123
```

---

## Error Responses

All endpoints return consistent error format:

```json
{
  "error": "error_code",
  "message": "Human-readable error message"
}
```

**Common Error Codes:**
- `unauthorized` - Missing or invalid authentication
- `forbidden` - Insufficient permissions
- `not_found` - Resource not found
- `bad_request` - Invalid request parameters
- `internal_error` - Server error
- `missing_api_key` - API key required
- `invalid_api_key` - Invalid API key
- `consumer_required` - Consumer parameter required
- `empty_message_ids` - Message IDs cannot be empty

---

## Rate Limiting

- **User endpoints**: 100 requests per minute per user
- **Outbox endpoints**: 1000 requests per minute per consumer
- **Health endpoints**: No rate limiting

---

## Versioning

Current API version: `v1`

All endpoints are prefixed with `/api/v1/`

---

## Support

For issues or questions, contact the development team.
