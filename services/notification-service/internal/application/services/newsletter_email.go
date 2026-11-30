// File: internal/application/services/newsletter_email.go
// Purpose: Email side-effects for blog.newsletter.* outbox events —
//          double-opt-in confirmation, welcome, and campaign fan-out.
//          Works with any SMTP provider incl. AWS SES; degrades to a no-op
//          when EMAIL_* is not configured so in-app notifications are unaffected.
// Layer: Application Services

package services

import (
	"context"
	"encoding/json"
	"fmt"
	"io"
	"net/http"
	"net/url"
	"strings"
	"time"

	"go.uber.org/zap"

	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/email"
	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
)

// NewsletterEmailHandler turns blog.newsletter.* events into outbound email.
type NewsletterEmailHandler struct {
	sender      email.Sender
	blogBaseURL string // e.g. http://blog-service:5290
	apiKey      string // inter-service key for subscriber export
	publicBase  string // public site URL for confirm/unsubscribe links
	httpClient  *http.Client
}

// NewNewsletterEmailHandler wires the handler. sender may be a NoopSender.
func NewNewsletterEmailHandler(sender email.Sender, blogBaseURL, apiKey, publicBase string) *NewsletterEmailHandler {
	return &NewsletterEmailHandler{
		sender:      sender,
		blogBaseURL: strings.TrimRight(blogBaseURL, "/"),
		apiKey:      apiKey,
		publicBase:  strings.TrimRight(publicBase, "/"),
		httpClient:  &http.Client{Timeout: 30 * time.Second},
	}
}

// Enabled reports whether a real email transport is configured.
func (h *NewsletterEmailHandler) Enabled() bool { return h.sender.Enabled() }

// HandleEvent processes one outbox payload (the serialized EventEnvelope).
// Returns nil for non-newsletter events and for handled newsletter events;
// errors are logged and returned so the caller can decide retry semantics.
func (h *NewsletterEmailHandler) HandleEvent(ctx context.Context, eventType string, payloadJSON string) error {
	if !strings.HasPrefix(eventType, "blog.newsletter.") {
		return nil
	}
	if !h.sender.Enabled() {
		logger.Debug("Newsletter email skipped — email sender disabled",
			zap.String("eventType", eventType))
		return nil
	}

	payload, err := unwrapPayload(payloadJSON)
	if err != nil {
		return fmt.Errorf("newsletter payload unwrap: %w", err)
	}

	switch eventType {
	case "blog.newsletter.subscribed":
		return h.sendConfirmation(ctx, payload)
	case "blog.newsletter.confirmed":
		return h.sendWelcome(ctx, payload)
	case "blog.newsletter.campaign":
		// Fan-out is long-running (per-recipient pacing) — run it detached so the
		// outbox polling loop is not blocked for the duration of a large campaign.
		// Retries are unsafe here anyway: a partially-sent campaign must not be
		// re-fanned-out, so failures are logged rather than returned for retry.
		go func() {
			if err := h.sendCampaign(context.WithoutCancel(ctx), payload); err != nil {
				logger.Error("Newsletter campaign fan-out failed",
					zap.String("subject", strField(payload, "subject")), zap.Error(err))
			}
		}()
		return nil
	default:
		return nil // unsubscribed etc. need no email
	}
}

// unwrapPayload extracts the domain payload from the EventEnvelope JSON.
// The blog outbox stores {"eventType":..., "payload": {...}} (camelCase).
func unwrapPayload(raw string) (map[string]interface{}, error) {
	var envelope map[string]interface{}
	if err := json.Unmarshal([]byte(raw), &envelope); err != nil {
		return nil, err
	}
	if nested, ok := envelope["payload"].(map[string]interface{}); ok {
		return nested, nil
	}
	// Some producers store the domain payload at top level.
	return envelope, nil
}

func strField(m map[string]interface{}, keys ...string) string {
	for _, k := range keys {
		if v, ok := m[k].(string); ok && v != "" {
			return v
		}
	}
	return ""
}

func (h *NewsletterEmailHandler) confirmURL(token string) string {
	return fmt.Sprintf("%s/api/v1/blog/newsletter/confirm?token=%s", h.publicBase, url.QueryEscape(token))
}

func (h *NewsletterEmailHandler) unsubscribeURL(token string) string {
	return fmt.Sprintf("%s/api/v1/blog/newsletter/unsubscribe?token=%s",
		h.publicBase, url.QueryEscape(token))
}

// sendConfirmation emails the double-opt-in link.
func (h *NewsletterEmailHandler) sendConfirmation(ctx context.Context, p map[string]interface{}) error {
	to := strField(p, "email")
	token := strField(p, "confirmToken", "confirm_token")
	if to == "" || token == "" {
		logger.Warn("newsletter.subscribed missing email/confirmToken — skipping email")
		return nil
	}
	link := h.confirmURL(token)
	text := fmt.Sprintf(
		"Please confirm your subscription by visiting:\n\n%s\n\n"+
			"If you did not request this, ignore this email.", link)
	html := fmt.Sprintf(
		`<p>Please confirm your subscription:</p><p><a href="%s">Confirm subscription</a></p>`+
			`<p>If you did not request this, ignore this email.</p>`, link)
	return h.sender.Send(ctx, email.Message{
		To: to, Subject: "Confirm your subscription", Text: text, HTML: html,
	})
}

// sendWelcome emails a short welcome after confirmation.
func (h *NewsletterEmailHandler) sendWelcome(ctx context.Context, p map[string]interface{}) error {
	to := strField(p, "email")
	if to == "" {
		return nil
	}
	return h.sender.Send(ctx, email.Message{
		To:      to,
		Subject: "You're subscribed",
		Text:    "Thanks for subscribing! You'll receive our latest posts by email.\n\nYou can unsubscribe at any time using the link in every email.",
		HTML:    `<p>Thanks for subscribing! You'll receive our latest posts by email.</p><p>You can unsubscribe at any time using the link in every email.</p>`,
	})
}

// sendCampaign fans out a campaign to all confirmed subscribers, each with a
// personal unsubscribe link (CAN-SPAM/GDPR compliant).
func (h *NewsletterEmailHandler) sendCampaign(ctx context.Context, p map[string]interface{}) error {
	subject := strField(p, "subject")
	body := strField(p, "bodyMarkdown", "body_markdown", "body")
	if subject == "" || body == "" {
		logger.Warn("newsletter.campaign missing subject/body — skipping")
		return nil
	}

	subscribers, err := h.fetchSubscribers(ctx)
	if err != nil {
		return fmt.Errorf("campaign subscriber fetch: %w", err)
	}
	logger.Info("Newsletter campaign fan-out starting",
		zap.String("subject", subject), zap.Int("recipients", len(subscribers)))

	var failures int
	for _, sub := range subscribers {
		unsubURL := ""
		if sub.UnsubscribeToken != "" {
			unsubURL = h.unsubscribeURL(sub.UnsubscribeToken)
		}
		unsubText := ""
		if unsubURL != "" {
			unsubText = fmt.Sprintf("\n\n---\nUnsubscribe: %s", unsubURL)
		}
		// RFC 8058 one-click unsubscribe headers (Gmail/Yahoo bulk-sender requirement).
		var headers map[string]string
		if unsubURL != "" {
			headers = map[string]string{
				"List-Unsubscribe":      fmt.Sprintf("<%s>", unsubURL),
				"List-Unsubscribe-Post": "List-Unsubscribe=One-Click",
			}
		}
		htmlBody := "<pre style=\"font-family:inherit;white-space:pre-wrap\">" + htmlEscape(body) + "</pre>"
		if unsubURL != "" {
			htmlBody += fmt.Sprintf(`<p style="font-size:12px;color:#666"><a href="%s">Unsubscribe</a></p>`, unsubURL)
		}
		msg := email.Message{
			To:      sub.Email,
			Subject: subject,
			Text:    body + unsubText,
			HTML:    htmlBody,
			Headers: headers,
		}
		if err := h.sender.Send(ctx, msg); err != nil {
			failures++
			// Mask the address — subscriber emails are PII and must not land in logs.
			logger.Warn("Campaign email failed for recipient",
				zap.String("to", maskEmail(sub.Email)), zap.Error(err))
		}
		// Gentle pacing — SES has sending quotas; avoid bursting.
		time.Sleep(50 * time.Millisecond)
	}
	logger.Info("Newsletter campaign fan-out complete",
		zap.String("subject", subject), zap.Int("sent", len(subscribers)-failures),
		zap.Int("failed", failures))
	return nil
}

func htmlEscape(s string) string {
	r := strings.NewReplacer("&", "&amp;", "<", "&lt;", ">", "&gt;")
	return r.Replace(s)
}

// maskEmail reduces a subscriber address to first-char + domain for logs.
func maskEmail(e string) string {
	at := strings.IndexByte(e, '@')
	if at <= 0 {
		return "***"
	}
	return e[:1] + "***" + e[at:]
}

type subscriber struct {
	Email           string `json:"email"`
	UnsubscribeToken string `json:"unsubscribeToken"`
}

// fetchSubscribers pages through the blog-service internal export endpoint.
func (h *NewsletterEmailHandler) fetchSubscribers(ctx context.Context) ([]subscriber, error) {
	var all []subscriber
	for offset := 0; ; offset += 1000 {
		u := fmt.Sprintf("%s/api/v1/blog/newsletter/internal/subscribers?confirmedOnly=true&limit=1000&offset=%d",
			h.blogBaseURL, offset)
		req, err := http.NewRequestWithContext(ctx, http.MethodGet, u, nil)
		if err != nil {
			return nil, err
		}
		if h.apiKey != "" {
			req.Header.Set("X-Api-Key", h.apiKey)
		}
		resp, err := h.httpClient.Do(req)
		if err != nil {
			return nil, err
		}
		body, err := io.ReadAll(io.LimitReader(resp.Body, 4<<20))
		resp.Body.Close()
		if err != nil {
			return nil, err
		}
		if resp.StatusCode != http.StatusOK {
			return nil, fmt.Errorf("subscriber export status %d: %s", resp.StatusCode, string(body[:min(len(body), 200)]))
		}
		var page struct {
			Subscribers []subscriber `json:"subscribers"`
			Count       int           `json:"count"`
		}
		if err := json.Unmarshal(body, &page); err != nil {
			return nil, fmt.Errorf("subscriber export decode: %w", err)
		}
		all = append(all, page.Subscribers...)
		if len(page.Subscribers) < 1000 {
			break
		}
	}
	return all, nil
}

func min(a, b int) int {
	if a < b {
		return a
	}
	return b
}
