package services

import (
	"context"
	"testing"

	"github.com/sancy1/alexander-portfolio-v2/services/notification-service/internal/infrastructure/email"
)

func TestUnwrapPayloadNested(t *testing.T) {
	raw := `{"eventType":"blog.newsletter.subscribed","payload":{"email":"a@b.c","confirmToken":"tok"}}`
	p, err := unwrapPayload(raw)
	if err != nil {
		t.Fatal(err)
	}
	if p["email"] != "a@b.c" || p["confirmToken"] != "tok" {
		t.Fatalf("unexpected payload: %v", p)
	}
}

func TestUnwrapPayloadFlat(t *testing.T) {
	raw := `{"email":"a@b.c","confirmToken":"tok"}`
	p, err := unwrapPayload(raw)
	if err != nil {
		t.Fatal(err)
	}
	if p["email"] != "a@b.c" {
		t.Fatalf("unexpected payload: %v", p)
	}
}

func TestHandleEventIgnoresNonNewsletter(t *testing.T) {
	h := NewNewsletterEmailHandler(email.NoopSender{}, "http://blog", "key", "http://site")
	if err := h.HandleEvent(context.Background(), "blog.post.published", "{}"); err != nil {
		t.Fatal(err)
	}
}

func TestHandleEventNoopWhenDisabled(t *testing.T) {
	h := NewNewsletterEmailHandler(email.NoopSender{}, "http://blog", "key", "http://site")
	// Noop sender → Enabled() false → early return, no error even with bad payload.
	if err := h.HandleEvent(context.Background(), "blog.newsletter.subscribed", "not-json"); err != nil {
		t.Fatal(err)
	}
}

func TestHandleEventBadPayloadReturnsError(t *testing.T) {
	// Enabled sender + malformed payload → error surfaces for logging.
	h := NewNewsletterEmailHandler(&fakeSender{enabled: true}, "http://blog", "key", "http://site")
	if err := h.HandleEvent(context.Background(), "blog.newsletter.subscribed", "not-json"); err == nil {
		t.Fatal("expected error for malformed payload")
	}
}

type fakeSender struct{ enabled bool }

func (f *fakeSender) Enabled() bool { return f.enabled }
func (f *fakeSender) Send(ctx context.Context, msg email.Message) error {
	return nil
}
