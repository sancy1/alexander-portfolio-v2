# Landing Page Service API Documentation

## Base URL
- **Development**: `http://localhost:5287`
- **Production**: `https://landing-page-service.yourdomain.com`

## Authentication

### JWT Authentication (Admin endpoints)
Admin endpoints require JWT authentication:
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
2. [Content Management](#content-management)
3. [Media Management](#media-management)
4. [Configuration](#configuration)
5. [Outbox (Inter-service)](#outbox-inter-service)
6. [Analytics](#analytics)
7. [Admin Management](#admin-management)

---

## Inter-Service Communication

### Notification Service Integration
Landing-page-service includes a background worker that polls notification-service's outbox for events from other services (auth-service, etc.).

**Configuration:**
- `NOTIFICATION_SERVICE_URL` - URL of notification-service (default: `http://localhost:8081`)
- `InterService:ApiKey` - API key for inter-service authentication

**Polling Behavior:**
- Polls every 10 seconds
- Batch size: 20 messages per poll
- Uses consumer ID: `landing-page-service`
- Processes events through `IEventHandlerRegistry` for dispatch

**Event Flow:**
1. Notification-service relays events from auth-service and other sources
2. Landing-page-service polls notification-service's `/api/v1/outbox/pending?consumer=landing-page-service`
3. Events are ingested into landing's inbox for idempotency
4. Events are dispatched to registered handlers via `IEventHandlerRegistry`
5. Messages are acknowledged to notification-service via `/api/v1/outbox/ack`

**Supported Event Types:**
- `auth.user.created` - User registration events
- `auth.user.updated` - User profile updates
- `auth.user.deleted` - User deletion events
- `auth.admin.created` - Admin user creation
- `auth.admin.updated` - Admin user updates
- `auth.admin.deleted` - Admin user deletion
- `notification.created` - Notification creation events

---

## Health & Status

### GET /api/v1/health
Health check endpoint.

**Request:**
```http
GET /api/v1/health HTTP/1.1
Host: localhost:5287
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

### GET /api/v1/health/ping
Liveness ping endpoint.

**Request:**
```http
GET /api/v1/health/ping HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "message": "pong",
  "timestamp": "2026-11-24T11:45:00Z"
}
```

**Postman:** No authentication required

---

### GET /api/v1/health/dependencies
Full dependency check (database + Redis).

**Request:**
```http
GET /api/v1/health/dependencies HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "status": "healthy",
  "database": {
    "ok": true,
    "probe": "SELECT 1",
    "provider": "Npgsql.EntityFrameworkCore.PostgreSQL"
  },
  "redis": {
    "ok": true,
    "probe": "SET/GET/REMOVE"
  },
  "timestamp": "2026-11-24T11:45:00Z"
}
```

**Postman:** No authentication required

---

### GET /api/v1/health/db
Database-only health check.

**Request:**
```http
GET /api/v1/health/db HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "ok": true,
  "probe": "SELECT 1",
  "provider": "Npgsql.EntityFrameworkCore.PostgreSQL"
}
```

**Postman:** No authentication required

---

### GET /api/v1/health/redis
Redis-only health check.

**Request:**
```http
GET /api/v1/health/redis HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "ok": true,
  "probe": "SET/GET/REMOVE"
}
```

**Postman:** No authentication required

---

## Content Management

### GET /api/v1/content
Get all published content sections.

**Request:**
```http
GET /api/v1/content HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
[
  {
    "id": "uuid",
    "sectionType": "intro",
    "content": {
      "headline": "Welcome to My Portfolio",
      "subheadline": "Full Stack Developer",
      "description": "I build amazing web applications",
      "ctaText": "View Projects",
      "ctaUrl": "/projects"
    },
    "isPublished": true,
    "displayOrder": 0,
    "version": 1,
    "createdAt": "2026-11-24T11:45:00Z",
    "updatedAt": "2026-11-24T11:45:00Z"
  }
]
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/content`
- No authentication required

---

### GET /api/v1/content/{sectionType}
Get specific content section by type.

**Path Parameters:**
- `sectionType` (string) - Content section type (intro, identity, story, values, interest, passion, hobbies, beyond-code, quote)

**Request:**
```http
GET /api/v1/content/intro HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "id": "uuid",
  "sectionType": "intro",
  "content": {
    "headline": "Welcome to My Portfolio",
    "subheadline": "Full Stack Developer",
    "description": "I build amazing web applications",
    "ctaText": "View Projects",
    "ctaUrl": "/projects"
  },
  "isPublished": true,
  "displayOrder": 0,
  "version": 1,
  "createdAt": "2026-11-24T11:45:00Z",
  "updatedAt": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/content/{{section_type}}`
- No authentication required

---

### PUT /api/v1/content/{sectionType}
Update specific content section (Admin only).

**Authentication:** JWT Required (Admin role)

**Path Parameters:**
- `sectionType` (string) - Content section type

**Request Body:**
```json
{
  "headline": "Updated Headline",
  "subheadline": "Senior Developer",
  "description": "Updated description",
  "ctaText": "Get Started",
  "ctaUrl": "/start"
}
```

**Request:**
```http
PUT /api/v1/content/intro HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "headline": "Updated Headline",
  "subheadline": "Senior Developer",
  "description": "Updated description",
  "ctaText": "Get Started",
  "ctaUrl": "/start"
}
```

**Response:**
```json
{
  "message": "Intro content updated successfully",
  "timestamp": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: PUT
- URL: `{{base_url}}/api/v1/content/{{section_type}}`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with content updates

---

## Media Management

### GET /api/v1/media
Get all active media assets.

**Request:**
```http
GET /api/v1/media HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
[
  {
    "id": "uuid",
    "fileName": "profile.jpg",
    "contentType": "image/jpeg",
    "fileSize": 1024000,
    "storageProvider": "local",
    "publicUrl": "https://example.com/media/profile.jpg",
    "category": "image",
    "altText": "Profile picture",
    "isActive": true,
    "createdAt": "2026-11-24T11:45:00Z"
  }
]
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/media`
- No authentication required

---

### GET /api/v1/media/{id}
Get specific media asset by ID.

**Path Parameters:**
- `id` (uuid) - Media asset ID

**Request:**
```http
GET /api/v1/media/media-uuid HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "id": "uuid",
  "fileName": "profile.jpg",
  "contentType": "image/jpeg",
  "fileSize": 1024000,
  "storageProvider": "local",
  "publicUrl": "https://example.com/media/profile.jpg",
  "category": "image",
  "altText": "Profile picture",
  "isActive": true,
  "createdAt": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/media/{{media_id}}`
- No authentication required

---

### GET /api/v1/media/category/{category}
Get media assets by category.

**Path Parameters:**
- `category` (string) - Media category (image, video, document)

**Request:**
```http
GET /api/v1/media/category/image HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
[
  {
    "id": "uuid",
    "fileName": "profile.jpg",
    "contentType": "image/jpeg",
    "fileSize": 1024000,
    "storageProvider": "local",
    "publicUrl": "https://example.com/media/profile.jpg",
    "category": "image",
    "altText": "Profile picture",
    "isActive": true,
    "createdAt": "2026-11-24T11:45:00Z"
  }
]
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/media/category/{{category}}`
- No authentication required

---

### POST /api/v1/media
Upload a new media asset (Admin only).

**Authentication:** JWT Required (Admin role)

**Request:**
```http
POST /api/v1/media HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
Content-Type: multipart/form-data

--boundary
Content-Disposition: form-data; name="file"; filename="image.jpg"
Content-Type: image/jpeg

<binary image data>
--boundary
Content-Disposition: form-data; name="category"

image
--boundary
Content-Disposition: form-data; name="altText"

Profile picture
--boundary--
```

**Response:**
```json
{
  "id": "uuid",
  "fileName": "image.jpg",
  "contentType": "image/jpeg",
  "fileSize": 1024000,
  "storageProvider": "local",
  "publicUrl": "https://example.com/media/image.jpg",
  "category": "image",
  "altText": "Profile picture",
  "isActive": true,
  "createdAt": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/media`
- Headers: `Authorization: Bearer {{jwt_token}}`
- Body: form-data with `file`, `category`, and `altText` fields

---

### DELETE /api/v1/media/{id}
Delete a media asset (Admin only).

**Authentication:** JWT Required (Admin role)

**Path Parameters:**
- `id` (uuid) - Media asset ID

**Request:**
```http
DELETE /api/v1/media/media-uuid HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Media asset deleted successfully"
}
```

**Postman:**
- Method: DELETE
- URL: `{{base_url}}/api/v1/media/{{media_id}}`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

## Configuration

### GET /api/v1/config
Get all site configurations.

**Request:**
```http
GET /api/v1/config HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
[
  {
    "id": "uuid",
    "configKey": "theme",
    "configValue": {
      "mode": "dark",
      "primaryColor": "#007bff",
      "secondaryColor": "#6c757d"
    },
    "description": "Site theme configuration",
    "isActive": true,
    "createdAt": "2026-11-24T11:45:00Z",
    "updatedAt": "2026-11-24T11:45:00Z"
  }
]
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/config`
- No authentication required

---

### GET /api/v1/config/{key}
Get specific configuration by key.

**Path Parameters:**
- `key` (string) - Configuration key (theme, seo, social)

**Request:**
```http
GET /api/v1/config/theme HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "id": "uuid",
  "configKey": "theme",
  "configValue": {
    "mode": "dark",
    "primaryColor": "#007bff",
    "secondaryColor": "#6c757d"
  },
  "description": "Site theme configuration",
  "isActive": true,
  "createdAt": "2026-11-24T11:45:00Z",
  "updatedAt": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/config/{{config_key}}`
- No authentication required

---

### GET /api/v1/config/theme
Get theme configuration.

**Request:**
```http
GET /api/v1/config/theme HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "mode": "dark",
  "primaryColor": "#007bff",
  "secondaryColor": "#6c757d",
  "fontFamily": "Inter",
  "borderRadius": "8px"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/config/theme`
- No authentication required

---

### GET /api/v1/config/seo
Get SEO configuration.

**Request:**
```http
GET /api/v1/config/seo HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "title": "My Portfolio",
  "description": "Welcome to my portfolio",
  "keywords": ["portfolio", "developer", "web"],
  "ogImage": "https://example.com/og-image.jpg",
  "twitterHandle": "@username"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/config/seo`
- No authentication required

---

### GET /api/v1/config/social
Get social links configuration.

**Request:**
```http
GET /api/v1/config/social HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "github": "https://github.com/user",
  "linkedin": "https://linkedin.com/in/user",
  "twitter": "https://twitter.com/user",
  "email": "user@example.com"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/config/social`
- No authentication required

---

### PUT /api/v1/config/{key}
Update specific configuration (Admin only).

**Authentication:** JWT Required (Admin role)

**Path Parameters:**
- `key` (string) - Configuration key

**Request Body:**
```json
{
  "mode": "light",
  "primaryColor": "#28a745",
  "secondaryColor": "#dc3545"
}
```

**Request:**
```http
PUT /api/v1/config/theme HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "mode": "light",
  "primaryColor": "#28a745",
  "secondaryColor": "#dc3545"
}
```

**Response:**
```json
{
  "message": "Config theme updated successfully",
  "timestamp": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: PUT
- URL: `{{base_url}}/api/v1/config/{{config_key}}`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with config updates

---

### PUT /api/v1/config
Update multiple configurations (Admin only).

**Authentication:** JWT Required (Admin role)

**Request Body:**
```json
{
  "theme": {
    "mode": "dark",
    "primaryColor": "#007bff"
  },
  "seo": {
    "title": "Updated Portfolio"
  }
}
```

**Request:**
```http
PUT /api/v1/config HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "theme": {
    "mode": "dark",
    "primaryColor": "#007bff"
  },
  "seo": {
    "title": "Updated Portfolio"
  }
}
```

**Response:**
```json
{
  "message": "Configs updated successfully",
  "timestamp": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: PUT
- URL: `{{base_url}}/api/v1/config`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with multiple config updates

---

## Outbox (Inter-service)

### GET /api/v1/outbox/pending
Get pending outbox messages for a specific consumer.

**Authentication:** API Key Required

**Query Parameters:**
- `consumer` (string, required) - Consumer identifier (e.g., "notification-service")
- `limit` (int, optional, default: 20, max: 100) - Maximum messages to return

**Request:**
```http
GET /api/v1/outbox/pending?consumer=notification-service&limit=20 HTTP/1.1
Host: localhost:5287
X-Api-Key: <INTER_SERVICE_API_KEY>
```

**Response:**
```json
{
  "messages": [
    {
      "id": "outbox-uuid",
      "eventType": "landing.content.updated",
      "routingKey": "landing.content.updated",
      "payload": "{\"contentType\": \"intro\", ...}",
      "createdAt": "2026-11-24T11:45:00Z"
    }
  ],
  "count": 1
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/outbox/pending?consumer=notification-service&limit=20`
- Headers: `X-Api-Key: {{inter_service_api_key}}`

---

### POST /api/v1/outbox/ack
Acknowledge processed outbox messages for a specific consumer.

**Authentication:** API Key Required

**Request Body:**
```json
{
  "consumer": "notification-service",
  "messageIds": [
    "outbox-uuid-1",
    "outbox-uuid-2"
  ]
}
```

**Request:**
```http
POST /api/v1/outbox/ack HTTP/1.1
Host: localhost:5287
X-Api-Key: <INTER_SERVICE_API_KEY>
Content-Type: application/json

{
  "consumer": "notification-service",
  "messageIds": [
    "outbox-uuid-1",
    "outbox-uuid-2"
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
GET /api/v1/outbox/status?consumer=notification-service HTTP/1.1
Host: localhost:5287
X-Api-Key: <INTER_SERVICE_API_KEY>
```

**Response:**
```json
{
  "consumer_id": "notification-service",
  "total_messages": 15,
  "processed_count": 12,
  "pending_count": 3,
  "error_count": 0,
  "last_processed_at": "2026-11-24T11:45:00Z",
  "last_created_at": "2026-11-24T11:40:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/outbox/status?consumer=notification-service`
- Headers: `X-Api-Key: {{inter_service_api_key}}`

---

## Analytics

### GET /api/v1/analytics/page-views
Get page view analytics.

**Request:**
```http
GET /api/v1/analytics/page-views?days=30 HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "totalPageViews": 1500,
  "uniqueVisitors": 800,
  "totalContentViews": 2500,
  "averageSessionDuration": 0,
  "topPages": [
    {
      "pagePath": "/",
      "viewCount": 500,
      "uniqueVisitors": 300
    }
  ],
  "topContent": [],
  "periodDays": 30
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/analytics/page-views?days=30`
- No authentication required

---

### GET /api/v1/analytics/content-views
Get content view analytics.

**Request:**
```http
GET /api/v1/analytics/content-views?days=30 HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "totalPageViews": 1500,
  "uniqueVisitors": 800,
  "totalContentViews": 2500,
  "averageSessionDuration": 0,
  "topPages": [],
  "topContent": [
    {
      "contentSection": "intro",
      "viewCount": 800,
      "uniqueVisitors": 400
    }
  ],
  "periodDays": 30
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/analytics/content-views?days=30`
- No authentication required

---

### POST /api/v1/analytics/track
Track an analytics event.

**Request Body:**
```json
{
  "eventType": "page_view",
  "pagePath": "/",
  "contentSection": "intro",
  "sessionId": "session-123",
  "metadata": {
    "referrer": "https://google.com"
  }
}
```

**Request:**
```http
POST /api/v1/analytics/track HTTP/1.1
Host: localhost:5287
Content-Type: application/json

{
  "eventType": "page_view",
  "pagePath": "/",
  "contentSection": "intro",
  "sessionId": "session-123",
  "metadata": {
    "referrer": "https://google.com"
  }
}
```

**Response:**
```json
{
  "message": "Event tracked successfully",
  "eventId": "uuid"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/analytics/track`
- Headers: `Content-Type: application/json`
- Body: raw JSON with event data

---

### GET /api/v1/analytics/summary
Get comprehensive analytics summary.

**Request:**
```http
GET /api/v1/analytics/summary?days=30 HTTP/1.1
Host: localhost:5287
```

**Response:**
```json
{
  "totalPageViews": 1500,
  "uniqueVisitors": 800,
  "totalContentViews": 2500,
  "averageSessionDuration": 0,
  "topPages": [
    {
      "pagePath": "/",
      "viewCount": 500,
      "uniqueVisitors": 300
    }
  ],
  "topContent": [
    {
      "contentSection": "intro",
      "viewCount": 800,
      "uniqueVisitors": 400
    }
  ],
  "periodDays": 30
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/analytics/summary?days=30`
- No authentication required

---

## Admin Management

### GET /api/v1/admin/status
Get admin system status.

**Authentication:** JWT Required (Admin role)

**Request:**
```http
GET /api/v1/admin/status HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "status": "operational",
  "service": "LandingPageService",
  "timestamp": "2026-11-24T11:45:00Z",
  "adminUser": "admin@example.com"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/admin/status`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### GET /api/v1/admin/content
Get content management overview.

**Authentication:** JWT Required (Admin role)

**Request:**
```http
GET /api/v1/admin/content HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "contentSections": [
    {
      "id": "uuid",
      "sectionType": "intro",
      "isPublished": true,
      "displayOrder": 0,
      "version": 1,
      "createdAt": "2026-11-24T11:45:00Z",
      "updatedAt": "2026-11-24T11:45:00Z"
    }
  ],
  "mediaAssets": [
    {
      "id": "uuid",
      "fileName": "profile.jpg",
      "contentType": "image/jpeg",
      "fileSize": 1024000,
      "category": "image",
      "isActive": true,
      "createdAt": "2026-11-24T11:45:00Z"
    }
  ],
  "summary": {
    "totalContentSections": 9,
    "publishedContentSections": 9,
    "totalMediaAssets": 5,
    "activeMediaAssets": 5
  },
  "timestamp": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/admin/content`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### POST /api/v1/admin/content
Manage content (bulk operations).

**Authentication:** JWT Required (Admin role)

**Request Body:**
```json
{
  "action": "publish",
  "sectionType": "intro"
}
```

**Request:**
```http
POST /api/v1/admin/content HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "action": "publish",
  "sectionType": "intro"
}
```

**Response:**
```json
{
  "message": "Content management endpoint - use specific content endpoints for CRUD operations",
  "timestamp": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/admin/content`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with action

---

### DELETE /api/v1/admin/content/{id}
Delete content section by ID.

**Authentication:** JWT Required (Admin role)

**Path Parameters:**
- `id` (uuid) - Content section ID

**Request:**
```http
DELETE /api/v1/admin/content/content-uuid HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "Content section content-uuid deleted successfully",
  "timestamp": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: DELETE
- URL: `{{base_url}}/api/v1/admin/content/{{content_id}}`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### GET /api/v1/admin/users
Get user management overview with analytics.

**Authentication:** JWT Required (Admin role)

**Request:**
```http
GET /api/v1/admin/users HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "message": "User management endpoint - analytics data available",
  "analytics": {
    "uniqueVisitors": 800,
    "eventCountByType": {
      "page_view": 1500,
      "content_view": 2500
    },
    "periodDays": 30
  },
  "timestamp": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/admin/users`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### GET /api/v1/admin/system/health
Get detailed system health for admins.

**Authentication:** JWT Required (Admin role)

**Request:**
```http
GET /api/v1/admin/system/health HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
```

**Response:**
```json
{
  "status": "healthy",
  "service": "LandingPageService",
  "version": "1.0.0",
  "timestamp": "2026-11-24T11:45:00Z",
  "adminUser": "admin@example.com",
  "environment": "Production",
  "database": {
    "connected": true,
    "contentSections": 9,
    "mediaAssets": 5,
    "siteConfigs": 3
  }
}
```

**Postman:**
- Method: GET
- URL: `{{base_url}}/api/v1/admin/system/health`
- Headers: `Authorization: Bearer {{jwt_token}}`

---

### POST /api/v1/admin/test/emit-notification
Emit a test notification event to the outbox.

**Authentication:** JWT Required (Admin role)

**Request Body:**
```json
{
  "userId": "user-uuid",
  "userType": "admin",
  "eventType": "admin.test",
  "message": "Test notification from landing-page-service"
}
```

**Request:**
```http
POST /api/v1/admin/test/emit-notification HTTP/1.1
Host: localhost:5287
Authorization: Bearer <JWT_TOKEN>
Content-Type: application/json

{
  "userId": "user-uuid",
  "userType": "admin",
  "eventType": "admin.test",
  "message": "Test notification from landing-page-service"
}
```

**Response:**
```json
{
  "message": "Test notification event emitted successfully",
  "eventId": "uuid",
  "timestamp": "2026-11-24T11:45:00Z"
}
```

**Postman:**
- Method: POST
- URL: `{{base_url}}/api/v1/admin/test/emit-notification`
- Headers: `Authorization: Bearer {{jwt_token}}`, `Content-Type: application/json`
- Body: raw JSON with event data

---

## Environment Variables for Postman

Create these variables in Postman:

```
base_url = http://localhost:5287
jwt_token = <your_jwt_token>
inter_service_api_key = <your_api_key>
media_id = media-uuid
content_id = content-uuid
section_type = intro
config_key = theme
category = image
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
- `file_too_large` - Uploaded file exceeds size limit
- `invalid_file_type` - Unsupported file type

---

## Rate Limiting

- **Content endpoints**: 100 requests per minute per IP
- **Admin endpoints**: 50 requests per minute per user
- **Media endpoints**: 20 requests per minute per user
- **Outbox endpoints**: 1000 requests per minute per consumer
- **Analytics endpoints**: 10 requests per minute per IP
- **Health endpoints**: No rate limiting

---

## Versioning

Current API version: `v1`

All endpoints are prefixed with `/api/v1/`

---

## Support

For issues or questions, contact the development team.
