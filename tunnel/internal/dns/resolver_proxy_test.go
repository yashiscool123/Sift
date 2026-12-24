package dns

import (
	"testing"

	miekgdns "github.com/miekg/dns"
)

func TestConfigureIgnoresUnspecifiedZeroAddress(t *testing.T) {
	r := NewResolver(nil)
	r.Configure(ProtocolPlain, "1.1.1.1", "8.8.8.8", "")
	r.Configure(ProtocolPlain, "0.0.0.0", "0.0.0.0", "")

	r.mu.RLock()
	primary := r.primaryServer
	fallback := r.fallbackServer
	r.mu.RUnlock()

	if primary != "1.1.1.1" {
		t.Fatalf("primaryServer overwritten with %q, want 1.1.1.1", primary)
	}
	if fallback != "8.8.8.8" {
		t.Fatalf("fallbackServer overwritten with %q, want 8.8.8.8", fallback)
	}
}

func TestQueryPlainRejectsZeroAddress(t *testing.T) {
	r := NewResolver(nil)
	msg := new(miekgdns.Msg)
	msg.SetQuestion("example.com.", miekgdns.TypeA)
	raw, err := msg.Pack()
	if err != nil {
		t.Fatalf("pack: %v", err)
	}
	if _, err := r.queryPlain(raw, "0.0.0.0"); err == nil {
		t.Fatal("expected error for 0.0.0.0 DNS server, got nil")
	}
}
