package main

import (
	"os"
	"path/filepath"
	"testing"
)

func TestRuleCheckerKeywordWildcardRegexAndWhitelist(t *testing.T) {
	dir := t.TempDir()
	path := filepath.Join(dir, "rules.txt")
	rules := `HOST-KEYWORD,tracker,REJECT
DOMAIN-WILDCARD,*.ads.*.test,REJECT
DOMAIN-REGEX,^ad[0-9]+\.regex\.test$,REJECT
HOST-SUFFIX,tracker-safe.test,PASS
HOST-KEYWORD,safe-keyword,PASS
DOMAIN-REGEX,^allow[0-9]+\.regex\.test$,PASS
ML,doubleclick.test,ml_ads
ML-EXCEPTION,allowed-ml.test,PASS
`
	if err := os.WriteFile(path, []byte(rules), 0o600); err != nil {
		t.Fatal(err)
	}
	checker := newRuleChecker()
	loaded, skipped, err := checker.loadRules(path)
	if err != nil {
		t.Fatalf("loadRules: %v", err)
	}
	if loaded != 8 || len(skipped) != 0 {
		t.Fatalf("loaded=%d skipped=%d (%v), want 8 and 0", loaded, len(skipped), skipped)
	}

	cases := map[string]int{
		"my-tracker-site.test":        1,
		"x.ads.example.test":          1,
		"ad12.regex.test":             1,
		"allow12.regex.test":          0,
		"sub.tracker-safe.test":       0,
		"x.tracker.safe-keyword.test": 0,
		"doubleclick.test":            1,
		"sub.doubleclick.test":        -1,
		"clean.test":                  -1,
	}
	for domain, want := range cases {
		if got := checker.HasCustomRule(domain); got != want {
			t.Errorf("HasCustomRule(%q) = %d, want %d", domain, got, want)
		}
	}
	if reason := checker.GetBlockReason("doubleclick.test"); reason != "ml_ads" {
		t.Errorf("GetBlockReason(doubleclick.test) = %q, want ml_ads", reason)
	}
}

func TestRuleCheckerLiveMLAndExcludeLan(t *testing.T) {
	dir := t.TempDir()
	path := filepath.Join(dir, "rules.txt")
	if err := os.WriteFile(path, []byte("ML-EXCEPTION,allowed.test,PASS\n"), 0o600); err != nil {
		t.Fatal(err)
	}
	checker := newRuleChecker()
	if _, _, err := checker.loadRules(path); err != nil {
		t.Fatal(err)
	}
	type event struct {
		domain   string
		category string
		score    int
		blocked  bool
	}
	var events []event
	checker.setML(true, false, func(domain, category string, score int, _ float64, blocked bool) {
		events = append(events, event{domain, category, score, blocked})
	})

	if got := checker.HasCustomRule("adservice.example.com"); got != 1 {
		t.Fatalf("HasCustomRule(adservice.example.com) = %d, want 1", got)
	}
	if reason := checker.GetBlockReason("adservice.example.com"); reason != "ml_ads" {
		t.Fatalf("reason = %q, want ml_ads", reason)
	}
	if got := checker.HasCustomRule("clean.example.com"); got != -1 {
		t.Fatalf("HasCustomRule(clean.example.com) = %d, want -1", got)
	}
	if len(events) != 2 || events[0].category != "ads" || !events[0].blocked || events[1].blocked {
		t.Fatalf("unexpected ML events: %+v", events)
	}

	checker.setML(true, true, nil)
	if got := checker.HasCustomRule("tracker.example.com"); got != -1 {
		t.Fatalf("paused ML should not block: got %d", got)
	}

	checker.setExcludeLan(true)
	if got := checker.HasCustomRule("printer.local"); got != 0 {
		t.Fatalf("exclude LAN should allow printer.local: got %d", got)
	}
	if got := checker.HasCustomRule("router"); got != 0 {
		t.Fatalf("exclude LAN should allow single-label names: got %d", got)
	}
}
