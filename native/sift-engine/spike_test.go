package main

import (
	"encoding/json"
	"fmt"
	"net"
	"os"
	"path/filepath"
	"strings"
	"sync"
	"testing"
	"time"

	"github.com/miekg/dns"
	tunnel "github.com/nqmgaming/blockads-tunnel"
)

// ── Test fixtures ────────────────────────────────────────────────────────────

// startStubUpstream starts a loopback UDP DNS server that answers every A query
// with 203.0.113.7 and every AAAA query with 2001:db8::7, so the allow path
// never depends on the internet.
func startStubUpstream(t *testing.T) string {
	t.Helper()
	pc, err := net.ListenPacket("udp", "127.0.0.1:0")
	if err != nil {
		t.Fatalf("stub upstream listen: %v", err)
	}
	started := make(chan struct{})
	srv := &dns.Server{
		PacketConn:        pc,
		NotifyStartedFunc: func() { close(started) },
		Handler: dns.HandlerFunc(func(w dns.ResponseWriter, r *dns.Msg) {
			m := new(dns.Msg)
			m.SetReply(r)
			if len(r.Question) > 0 {
				name := r.Question[0].Name
				var rdata string
				switch r.Question[0].Qtype {
				case dns.TypeA:
					rdata = "203.0.113.7"
				case dns.TypeAAAA:
					rdata = "2001:db8::7"
				}
				if rdata != "" {
					if rr, err := dns.NewRR(fmt.Sprintf("%s 60 IN %s %s", name, dns.TypeToString[r.Question[0].Qtype], rdata)); err == nil {
						m.Answer = append(m.Answer, rr)
					}
				}
			}
			_ = w.WriteMsg(m)
		}),
	}
	go func() { _ = srv.ActivateAndServe() }()
	select {
	case <-started:
	case <-time.After(3 * time.Second):
		t.Fatal("stub upstream did not start")
	}
	t.Cleanup(func() { _ = srv.Shutdown() })
	return pc.LocalAddr().String()
}

func freeLoopbackPort(t *testing.T) int {
	t.Helper()
	pc, err := net.ListenPacket("udp", "127.0.0.1:0")
	if err != nil {
		t.Fatalf("reserve port: %v", err)
	}
	port := pc.LocalAddr().(*net.UDPAddr).Port
	_ = pc.Close()
	return port
}

func writeFilterList(t *testing.T, domains ...string) (triePath, bloomPath string) {
	t.Helper()
	dir := t.TempDir()
	in := filepath.Join(dir, "adlist.txt")
	if err := os.WriteFile(in, []byte(strings.Join(domains, "\n")+"\n"), 0o600); err != nil {
		t.Fatal(err)
	}
	triePath = filepath.Join(dir, "adlist.trie")
	bloomPath = filepath.Join(dir, "adlist.bloom")
	n, err := tunnel.CompileFilterList(in, triePath, bloomPath)
	if err != nil {
		t.Fatalf("CompileFilterList: %v", err)
	}
	if n == 0 {
		t.Fatal("CompileFilterList compiled 0 rules")
	}
	return triePath, bloomPath
}

type eventLog struct {
	mu     sync.Mutex
	events []queryEvent
}

func (l *eventLog) add(ev queryEvent) {
	l.mu.Lock()
	l.events = append(l.events, ev)
	l.mu.Unlock()
}

func (l *eventLog) snapshot() []queryEvent {
	l.mu.Lock()
	defer l.mu.Unlock()
	return append([]queryEvent(nil), l.events...)
}

type testCallback struct{ log *eventLog }

func (c *testCallback) OnDNSQuery(domain string, blocked bool, queryType int, ms int64, appName, resolvedIP, blockedBy string) {
	c.log.add(queryEvent{domain, blocked, queryType, ms, appName, resolvedIP, blockedBy})
}

func exchange(t *testing.T, network, addr, name string, qtype uint16) *dns.Msg {
	t.Helper()
	m := new(dns.Msg)
	m.SetQuestion(dns.Fqdn(name), qtype)
	m.RecursionDesired = true
	c := &dns.Client{Net: network, Timeout: 3 * time.Second}
	resp, _, err := c.Exchange(m, addr)
	if err != nil {
		t.Fatalf("%s query %s over %s failed: %v", dns.TypeToString[qtype], name, network, err)
	}
	return resp
}

func answerValues(m *dns.Msg) []string {
	var out []string
	for _, rr := range m.Answer {
		switch v := rr.(type) {
		case *dns.A:
			out = append(out, v.A.String())
		case *dns.AAAA:
			out = append(out, v.AAAA.String())
		}
	}
	return out
}

func hasAnswer(m *dns.Msg, want string) bool {
	for _, v := range answerValues(m) {
		if v == want {
			return true
		}
	}
	return false
}

func waitForEvents(t *testing.T, log *eventLog, n int) []queryEvent {
	t.Helper()
	deadline := time.Now().Add(2 * time.Second)
	for time.Now().Before(deadline) {
		if ev := log.snapshot(); len(ev) >= n {
			return ev
		}
		time.Sleep(10 * time.Millisecond)
	}
	ev := log.snapshot()
	t.Fatalf("expected %d query log events, got %d", n, len(ev))
	return nil
}

const spikeRules = `# Sift Stage 2 spike rules
HOST-SUFFIX,custom-block.test,REJECT
HOST,exact-block.test,REJECT-DROP
HOST-SUFFIX,allow-override.example,REJECT
HOST-SUFFIX,allow-override.example,PASS
bare-block.test
HOST-KEYWORD,allowedkw,PASS
HOST,proxy.test,PROXY
`

// ── Tests ────────────────────────────────────────────────────────────────────

func TestRuleCheckerParsing(t *testing.T) {
	dir := t.TempDir()
	path := filepath.Join(dir, "rules.txt")
	if err := os.WriteFile(path, []byte(spikeRules), 0o600); err != nil {
		t.Fatal(err)
	}
	checker := newRuleChecker()
	loaded, skipped, err := checker.loadRules(path)
	if err != nil {
		t.Fatalf("loadRules: %v", err)
	}
	if loaded != 6 || len(skipped) != 1 {
		t.Fatalf("loaded=%d skipped=%d (%v), want 6 and 1", loaded, len(skipped), skipped)
	}

	cases := map[string]int{
		"custom-block.test":        1,
		"sub.custom-block.test":    1,
		"exact-block.test":         1,
		"allow-override.example":   0,
		"x.allow-override.example": 0,
		"bare-block.test":          1,
		"sub.bare-block.test":      1,
		"foo.allowedkw.test":       0,
		"clean.example.net":        -1,
		"custom-block.test.":       1,
	}
	for domain, want := range cases {
		if got := checker.HasCustomRule(domain); got != want {
			t.Errorf("HasCustomRule(%q) = %d, want %d", domain, got, want)
		}
	}
}

func TestStandaloneLoopbackUDPAndTCP(t *testing.T) {
	upstream := startStubUpstream(t)
	triePath, bloomPath := writeFilterList(t, "ads.example.com", "allow-override.example", "tracker.example.net")

	rulesFile := filepath.Join(t.TempDir(), "rules.txt")
	if err := os.WriteFile(rulesFile, []byte(spikeRules), 0o600); err != nil {
		t.Fatal(err)
	}
	checker := newRuleChecker()
	if _, _, err := checker.loadRules(rulesFile); err != nil {
		t.Fatalf("loadRules: %v", err)
	}

	events := &eventLog{}
	engine := tunnel.NewEngine()
	engine.SetDNS("PLAIN", upstream, upstream, "")
	engine.SetBlockResponseType("CUSTOM_IP")
	engine.SetDomainChecker(checker)
	engine.SetTries(triePath, "", bloomPath, "")
	engine.SetLogCallback(&testCallback{log: events})

	port := freeLoopbackPort(t)
	if err := engine.StartStandalone(port); err != nil {
		t.Fatalf("StartStandalone: %v", err)
	}
	defer engine.Stop()

	addr := fmt.Sprintf("127.0.0.1:%d", port)

	blockedUDP := []struct {
		name  string
		qtype uint16
		want  string
	}{
		{"custom-block.test", dns.TypeA, "0.0.0.0"},
		{"sub.custom-block.test", dns.TypeA, "0.0.0.0"},
		{"exact-block.test", dns.TypeA, "0.0.0.0"},
		{"ads.example.com", dns.TypeA, "0.0.0.0"},
		{"x.ads.example.com", dns.TypeA, "0.0.0.0"},
		{"custom-block.test", dns.TypeAAAA, "::"},
	}
	for _, tc := range blockedUDP {
		resp := exchange(t, "udp", addr, tc.name, tc.qtype)
		if resp.Rcode != dns.RcodeSuccess || !hasAnswer(resp, tc.want) {
			t.Errorf("UDP %s %s: rcode=%s answers=%v, want %s", dns.TypeToString[tc.qtype], tc.name, dns.RcodeToString[resp.Rcode], answerValues(resp), tc.want)
		}
	}

	allowedUDP := []string{"clean.example.net", "allow-override.example"}
	for _, name := range allowedUDP {
		resp := exchange(t, "udp", addr, name, dns.TypeA)
		if resp.Rcode != dns.RcodeSuccess || !hasAnswer(resp, "203.0.113.7") {
			t.Errorf("UDP A %s: rcode=%s answers=%v, want upstream 203.0.113.7", name, dns.RcodeToString[resp.Rcode], answerValues(resp))
		}
	}

	resp := exchange(t, "tcp", addr, "custom-block.test", dns.TypeA)
	if resp.Rcode != dns.RcodeSuccess || !hasAnswer(resp, "0.0.0.0") {
		t.Errorf("TCP blocked: rcode=%s answers=%v", dns.RcodeToString[resp.Rcode], answerValues(resp))
	}
	resp = exchange(t, "tcp", addr, "clean.example.net", dns.TypeA)
	if resp.Rcode != dns.RcodeSuccess || !hasAnswer(resp, "203.0.113.7") {
		t.Errorf("TCP allowed: rcode=%s answers=%v", dns.RcodeToString[resp.Rcode], answerValues(resp))
	}

	ev := waitForEvents(t, events, 10)
	var sawTrie, sawCustom, sawAllowed bool
	for _, e := range ev {
		switch e.Domain {
		case "ads.example.com":
			if e.Blocked && strings.Contains(e.BlockedBy, "adlist") {
				sawTrie = true
			}
		case "custom-block.test":
			if e.Blocked && e.BlockedBy == "custom_block" {
				sawCustom = true
			}
		case "clean.example.net":
			// Standalone forwarding logs an empty resolved IP, so check the verdict and reason.
			if !e.Blocked && e.BlockedBy == "" {
				sawAllowed = true
			}
		}
	}
	if !sawTrie || !sawCustom || !sawAllowed {
		t.Errorf("log events missing: trie=%v custom=%v allowed=%v events=%+v", sawTrie, sawCustom, sawAllowed, ev)
	}

	var stats tunnel.Stats
	if err := json.Unmarshal([]byte(engine.GetStats()), &stats); err != nil {
		t.Fatalf("GetStats: %v", err)
	}
	if stats.TotalQueries != 10 || stats.BlockedQueries != 7 {
		t.Errorf("stats total=%d blocked=%d, want 10 and 7", stats.TotalQueries, stats.BlockedQueries)
	}
}

func TestBlockResponseModes(t *testing.T) {
	upstream := startStubUpstream(t)
	rulesFile := filepath.Join(t.TempDir(), "rules.txt")
	if err := os.WriteFile(rulesFile, []byte("blocked.test\n"), 0o600); err != nil {
		t.Fatal(err)
	}

	cases := []struct {
		mode     string
		wantCode int
		wantIP   string
	}{
		{"CUSTOM_IP", dns.RcodeSuccess, "0.0.0.0"},
		{"NXDOMAIN", dns.RcodeNameError, ""},
		{"REFUSED", dns.RcodeRefused, ""},
	}
	for _, tc := range cases {
		t.Run(tc.mode, func(t *testing.T) {
			checker := newRuleChecker()
			if _, _, err := checker.loadRules(rulesFile); err != nil {
				t.Fatal(err)
			}
			engine := tunnel.NewEngine()
			engine.SetDNS("PLAIN", upstream, "", "")
			engine.SetBlockResponseType(tc.mode)
			engine.SetDomainChecker(checker)
			port := freeLoopbackPort(t)
			if err := engine.StartStandalone(port); err != nil {
				t.Fatalf("StartStandalone: %v", err)
			}
			defer engine.Stop()

			resp := exchange(t, "udp", fmt.Sprintf("127.0.0.1:%d", port), "blocked.test", dns.TypeA)
			if resp.Rcode != tc.wantCode {
				t.Fatalf("%s: rcode=%s, want %s", tc.mode, dns.RcodeToString[resp.Rcode], dns.RcodeToString[tc.wantCode])
			}
			if tc.wantIP != "" && !hasAnswer(resp, tc.wantIP) {
				t.Fatalf("%s: answers=%v, want %s", tc.mode, answerValues(resp), tc.wantIP)
			}
			if tc.wantIP == "" && len(resp.Answer) != 0 {
				t.Fatalf("%s: unexpected answers %v", tc.mode, answerValues(resp))
			}
		})
	}
}
