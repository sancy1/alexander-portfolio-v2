# Implementation Status — AI Blog & Newsletter

_Last updated: 2026-11-30_

## Backend: COMPLETE ✅

All business logic is implemented, tested, and building cleanly.

### AI Studio
- Conversational blog-brief endpoint: `POST /api/v1/ai/assist/blog-brief`
  (free-text idea → structured blog brief via LLM).
- Image-role model separation: `role="image"` supported in both the platform
  admin catalog (`admin_catalog_service.py`) and user BYOK custom providers
  (`custom_provider_service.py`, validated on add/update).
- `ImageService` provider resolution chain: user custom image model → user BYOK
  OpenAI key → platform `role='image'` catalog model → env fallback
  (`IMAGE_PROVIDER` / `OPENAI_IMAGE_MODEL`).
- 227/227 ai-studio tests pass.

### Blog Service
- Newsletter lifecycle: subscribe (double opt-in) → confirm → unsubscribe.
- Long-lived `unsubscribe_token` column + migration
  `20261130010000_NewsletterUnsubscribeToken` (required for CAN-SPAM/GDPR
  campaign unsubscribe links).
- Outbox events: `blog.newsletter.subscribed|confirmed|unsubscribed|campaign`
  carrying `confirmToken`/`unsubscribeToken`.
- Admin endpoints (`AdminOnly` policy):
  - `GET /api/v1/blog/newsletter/subscribers` (paginated, status filter, search)
  - `GET /api/v1/blog/newsletter/stats`
  - `DELETE /api/v1/blog/newsletter/subscribers/{id}` (GDPR erasure)
  - `POST /api/v1/blog/newsletter/subscribers/{id}/unsubscribe`
  - `POST /api/v1/blog/newsletter/subscribers/{id}/resubscribe`
- Service export: `GET /api/v1/blog/newsletter/internal/subscribers`
  (X-Api-Key, `notification-service` identity only) — integration point for
  Mailchimp/third-party sync.

### Notification Service
- `internal/infrastructure/email/sender.go`: stdlib SMTP client — STARTTLS (587)
  + implicit TLS (465). Works with AWS SES SMTP, SendGrid, Mailgun, Postmark.
  `NoopSender` fallback when unconfigured (nothing breaks).
- `internal/application/services/newsletter_email.go`: consumes
  `blog.newsletter.*` events → confirmation email, welcome email, campaign
  fan-out with per-subscriber unsubscribe links.
- Wired into the blog-service outbox ingestor (`main.go`), independent of
  in-app routing config.
- `go build ./...` clean; new handler tests pass.

## Remaining: ENV / OPS (user action required)

1. **AWS SES signup** — verify domain/sender, create SMTP credentials
   (IAM → SMTP username/password), request production access if in sandbox.
2. **Paste keys** into `services/notification-service/.env`:
   ```
   EMAIL_SMTP_HOST=email-smtp.<region>.amazonaws.com
   EMAIL_SMTP_PORT=587
   EMAIL_SMTP_USERNAME=<SES SMTP username>
   EMAIL_SMTP_PASSWORD=<SES SMTP password>
   EMAIL_FROM=noreply@yourdomain.com   # verified SES identity
   EMAIL_FROM_NAME=Alexander
   PUBLIC_BASE_URL=https://yourdomain.com   # real domain in prod
   BLOG_SERVICE_URL=http://localhost:5290
   ```
3. **Run the EF migration** (adds `unsubscribe_token` column):
   ```
   cd services/blog-service
   dotnet ef database update --project BlogService.Infrastructure --startup-project BlogService.API
   ```
4. **Restart** notification-service + blog-service after `.env` changes.
5. Inter-service keys already aligned:
   `NOTIFICATION_SERVICE_API_KEY` (notification) =
   `INTER_SERVICE_API_KEY_NOTIFICATION` (blog).

## Remaining: FRONTEND (not yet built)

- **Admin newsletter UI** — page calling the admin subscriber endpoints
  (list/filter/search, stats dashboard, delete, force-unsubscribe, resubscribe).
- **AI blog brief chat UI** — conversational interface for
  `/api/v1/ai/assist/blog-brief`.
- **Image model picker UI** — select/configure `role='image'` models (BYOK
  custom provider or platform catalog).

## Remaining: OPTIONAL / FUTURE

- **Mailchimp/third-party sync worker** — export endpoint exists; a scheduled
  sync job would be new code.
- Campaign email templates are currently plain-text/HTML-pre; branded templates
  would be a polish item.

## Known pre-existing issue (unrelated)

- `TestValidateTokenAcceptsAuthServiceClaims` in notification-service
  `internal/security` fails (HS256 deprecation) — predates this work.
