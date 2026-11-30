// File: internal/infrastructure/email/sender.go
// Purpose: Transactional email sender — SMTP (AWS SES SMTP endpoint or any
//          provider). Graceful degradation: when unconfigured, a NoopSender
//          logs and returns success so callers never fail on missing email.
// Layer: Infrastructure / Email

package email

import (
	"context"
	"crypto/tls"
	"fmt"
	"net"
	"net/smtp"
	"strings"
	"time"

	"go.uber.org/zap"

	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/pkg/logger"
)

// Message is a single outbound email.
type Message struct {
	To      string
	Subject string
	Text    string            // plain-text body (also used as fallback)
	HTML    string            // optional HTML body
	Headers map[string]string // optional extra headers (e.g. List-Unsubscribe)
}

// Sender delivers email. Implementations must be safe for concurrent use.
type Sender interface {
	// Send delivers one message. Returns nil on success or when the sender is
	// disabled (noop) — callers should treat disabled as "handled, skip".
	Send(ctx context.Context, msg Message) error
	// Enabled reports whether a real transport is configured.
	Enabled() bool
}

// Config configures the SMTP transport. Works with AWS SES SMTP credentials:
//
//	EMAIL_SMTP_HOST=email-smtp.<region>.amazonaws.com
//	EMAIL_SMTP_PORT=587
//	EMAIL_SMTP_USERNAME=<SES SMTP username>
//	EMAIL_SMTP_PASSWORD=<SES SMTP password>
//	EMAIL_FROM=noreply@yourdomain.com
type Config struct {
	Host     string
	Port     int
	Username string
	Password string
	From     string
	FromName string
}

// NewSender returns a configured SMTP sender, or a NoopSender when the
// essential fields (host + from) are missing.
func NewSender(cfg Config) Sender {
	if cfg.Host == "" || cfg.From == "" {
		logger.Info("Email sender disabled — EMAIL_SMTP_HOST/EMAIL_FROM not configured")
		return NoopSender{}
	}
	if cfg.Port == 0 {
		cfg.Port = 587
	}
	return &SMTPClient{cfg: cfg}
}

// NoopSender logs and drops messages — used when email is not configured so
// in-app notifications and event processing are unaffected.
type NoopSender struct{}

func (NoopSender) Enabled() bool { return false }

func (NoopSender) Send(ctx context.Context, msg Message) error {
	logger.Debug("Email disabled — dropping message",
		zap.String("to", msg.To),
		zap.String("subject", msg.Subject))
	return nil
}

// SMTPClient sends via net/smtp with STARTTLS (port 587) or implicit TLS
// (port 465). No external dependencies.
type SMTPClient struct {
	cfg Config
}

func (c *SMTPClient) Enabled() bool { return true }

// sanitizeHeader strips CR/LF from a header value or address so user-influenced
// content cannot inject additional SMTP headers or commands (CWE-93).
func sanitizeHeader(s string) string {
	return strings.Map(func(r rune) rune {
		if r == '\r' || r == '\n' {
			return ' '
		}
		return r
	}, s)
}

func (c *SMTPClient) Send(ctx context.Context, msg Message) error {
	addr := net.JoinHostPort(c.cfg.Host, fmt.Sprintf("%d", c.cfg.Port))

	var auth smtp.Auth
	if c.cfg.Username != "" {
		auth = smtp.PlainAuth("", c.cfg.Username, c.cfg.Password, c.cfg.Host)
	}

	from := sanitizeHeader(c.cfg.From)
	if c.cfg.FromName != "" {
		from = fmt.Sprintf("%s <%s>", sanitizeHeader(c.cfg.FromName), from)
	}
	to := sanitizeHeader(msg.To)
	subject := sanitizeHeader(msg.Subject)

	headers := []string{
		fmt.Sprintf("From: %s", from),
		fmt.Sprintf("To: %s", to),
		fmt.Sprintf("Subject: %s", subject),
		"MIME-Version: 1.0",
	}
	// Extra headers (List-Unsubscribe etc.) — keys and values sanitized.
	for k, v := range msg.Headers {
		k = sanitizeHeader(k)
		v = sanitizeHeader(v)
		if k == "" || v == "" {
			continue
		}
		headers = append(headers, fmt.Sprintf("%s: %s", k, v))
	}
	var body string
	if msg.HTML != "" {
		boundary := "np-boundary-7f3a9c"
		headers = append(headers,
			fmt.Sprintf("Content-Type: multipart/alternative; boundary=%q", boundary))
		body = fmt.Sprintf("--%s\r\nContent-Type: text/plain; charset=UTF-8\r\n\r\n%s\r\n"+
			"--%s\r\nContent-Type: text/html; charset=UTF-8\r\n\r\n%s\r\n--%s--\r\n",
			boundary, msg.Text, boundary, msg.HTML, boundary)
	} else {
		headers = append(headers, "Content-Type: text/plain; charset=UTF-8")
		body = msg.Text
	}
	headers = append(headers, "")
	raw := strings.Join(headers, "\r\n") + "\r\n" + body

	// Implicit TLS for port 465; STARTTLS otherwise.
	if c.cfg.Port == 465 {
		return c.sendOverTLS(ctx, msg, from, raw)
	}

	dialer := &net.Dialer{Timeout: 15 * time.Second}
	conn, err := dialer.DialContext(ctx, "tcp", addr)
	if err != nil {
		return fmt.Errorf("smtp dial %s: %w", addr, err)
	}
	defer conn.Close()

	client, err := smtp.NewClient(conn, c.cfg.Host)
	if err != nil {
		return fmt.Errorf("smtp client: %w", err)
	}
	defer client.Close()

	if ok, _ := client.Extension("STARTTLS"); ok {
		if err := client.StartTLS(&tls.Config{ServerName: c.cfg.Host, MinVersion: tls.VersionTLS12}); err != nil {
			return fmt.Errorf("smtp starttls: %w", err)
		}
	}
	if auth != nil {
		if err := client.Auth(auth); err != nil {
			return fmt.Errorf("smtp auth: %w", err)
		}
	}
	if err := client.Mail(from); err != nil {
		return fmt.Errorf("smtp mail from: %w", err)
	}
	if err := client.Rcpt(to); err != nil {
		return fmt.Errorf("smtp rcpt to: %w", err)
	}
	w, err := client.Data()
	if err != nil {
		return fmt.Errorf("smtp data: %w", err)
	}
	if _, err := w.Write([]byte(raw)); err != nil {
		return fmt.Errorf("smtp write: %w", err)
	}
	if err := w.Close(); err != nil {
		return fmt.Errorf("smtp data close: %w", err)
	}
	return client.Quit()
}

// sendOverTLS handles implicit-TLS (port 465) delivery.
func (c *SMTPClient) sendOverTLS(ctx context.Context, msg Message, from, raw string) error {
	addr := net.JoinHostPort(c.cfg.Host, "465")
	dialer := &net.Dialer{Timeout: 15 * time.Second}
	conn, err := dialer.DialContext(ctx, "tcp", addr)
	if err != nil {
		return fmt.Errorf("smtp tls dial: %w", err)
	}
	defer conn.Close()

	tlsConn := tls.Client(conn, &tls.Config{ServerName: c.cfg.Host, MinVersion: tls.VersionTLS12})
	if err := tlsConn.HandshakeContext(ctx); err != nil {
		return fmt.Errorf("smtp tls handshake: %w", err)
	}
	client, err := smtp.NewClient(tlsConn, c.cfg.Host)
	if err != nil {
		return fmt.Errorf("smtp tls client: %w", err)
	}
	defer client.Close()

	var auth smtp.Auth
	if c.cfg.Username != "" {
		auth = smtp.PlainAuth("", c.cfg.Username, c.cfg.Password, c.cfg.Host)
	}
	if auth != nil {
		if err := client.Auth(auth); err != nil {
			return fmt.Errorf("smtp auth: %w", err)
		}
	}
	if err := client.Mail(from); err != nil {
		return fmt.Errorf("smtp mail from: %w", err)
	}
	if err := client.Rcpt(sanitizeHeader(msg.To)); err != nil {
		return fmt.Errorf("smtp rcpt to: %w", err)
	}
	w, err := client.Data()
	if err != nil {
		return fmt.Errorf("smtp data: %w", err)
	}
	if _, err := w.Write([]byte(raw)); err != nil {
		return fmt.Errorf("smtp write: %w", err)
	}
	if err := w.Close(); err != nil {
		return fmt.Errorf("smtp data close: %w", err)
	}
	return client.Quit()
}
