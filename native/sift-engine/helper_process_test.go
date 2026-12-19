package main

import (
	"bufio"
	"bytes"
	"encoding/json"
	"fmt"
	"os"
	"os/exec"
	"path/filepath"
	"strconv"
	"strings"
	"testing"
	"time"

	"github.com/miekg/dns"
)

// TestHelperProcessLoopback builds sift-engine.exe, runs it headless on
// a loopback port, sends real DNS queries to it and checks its stdout.
func TestHelperProcessLoopback(t *testing.T) {
	dir := t.TempDir()
	exe := filepath.Join(dir, "sift-engine.exe")
	build := exec.Command("go", "build", "-o", exe, ".")
	if out, err := build.CombinedOutput(); err != nil {
		t.Fatalf("go build helper: %v\n%s", err, out)
	}

	upstream := startStubUpstream(t)
	port := freeLoopbackPort(t)
	rulesFile := filepath.Join(dir, "rules.txt")
	if err := os.WriteFile(rulesFile, []byte("HOST-SUFFIX,blocked.test,REJECT\nbare-block.test\n"), 0o600); err != nil {
		t.Fatal(err)
	}

	cmd := exec.Command(exe,
		"-port", strconv.Itoa(port),
		"-upstream", upstream,
		"-rules", rulesFile,
		"-response", "CUSTOM_IP")
	stdout, err := cmd.StdoutPipe()
	if err != nil {
		t.Fatal(err)
	}
	var stderr bytes.Buffer
	cmd.Stderr = &stderr
	if err := cmd.Start(); err != nil {
		t.Fatalf("start helper: %v", err)
	}
	defer func() {
		_ = cmd.Process.Kill()
		_ = cmd.Wait()
	}()

	lines := make(chan string, 64)
	go func() {
		sc := bufio.NewScanner(stdout)
		for sc.Scan() {
			lines <- sc.Text()
		}
		close(lines)
	}()

	ready := false
	var queryEvents []queryEvent
	timeout := time.After(20 * time.Second)
	for !ready {
		select {
		case line, ok := <-lines:
			if !ok {
				t.Fatalf("helper exited before READY; stderr:\n%s", stderr.String())
			}
			if strings.HasPrefix(line, "READY ") {
				want := fmt.Sprintf("READY 127.0.0.1:%d", port)
				if line != want {
					t.Fatalf("got %q, want %q", line, want)
				}
				ready = true
			}
		case <-timeout:
			t.Fatalf("helper did not print READY in time; stderr:\n%s", stderr.String())
		}
	}

	addr := fmt.Sprintf("127.0.0.1:%d", port)
	resp := exchange(t, "udp", addr, "sub.blocked.test", dns.TypeA)
	if resp.Rcode != dns.RcodeSuccess || !hasAnswer(resp, "0.0.0.0") {
		t.Fatalf("blocked over UDP: rcode=%s answers=%v", dns.RcodeToString[resp.Rcode], answerValues(resp))
	}
	resp = exchange(t, "udp", addr, "clean.example.net", dns.TypeA)
	if resp.Rcode != dns.RcodeSuccess || !hasAnswer(resp, "203.0.113.7") {
		t.Fatalf("allowed over UDP: rcode=%s answers=%v", dns.RcodeToString[resp.Rcode], answerValues(resp))
	}
	resp = exchange(t, "tcp", addr, "bare-block.test", dns.TypeA)
	if resp.Rcode != dns.RcodeSuccess || !hasAnswer(resp, "0.0.0.0") {
		t.Fatalf("blocked over TCP: rcode=%s answers=%v", dns.RcodeToString[resp.Rcode], answerValues(resp))
	}

	deadline := time.After(5 * time.Second)
	for len(queryEvents) < 3 {
		select {
		case line, ok := <-lines:
			if !ok {
				t.Fatalf("helper stdout closed; events=%+v stderr:\n%s", queryEvents, stderr.String())
			}
			if strings.HasPrefix(line, "QUERY ") {
				var ev queryEvent
				if err := json.Unmarshal([]byte(strings.TrimPrefix(line, "QUERY ")), &ev); err != nil {
					t.Fatalf("bad QUERY line %q: %v", line, err)
				}
				queryEvents = append(queryEvents, ev)
			}
		case <-deadline:
			t.Fatalf("timed out waiting for QUERY lines; got %+v stderr:\n%s", queryEvents, stderr.String())
		}
	}

	var blockedSuffix, blockedBare, allowed bool
	for _, ev := range queryEvents {
		switch ev.Domain {
		case "sub.blocked.test":
			blockedSuffix = ev.Blocked && ev.BlockedBy == "custom_block"
		case "bare-block.test":
			blockedBare = ev.Blocked
		case "clean.example.net":
			allowed = !ev.Blocked && ev.BlockedBy == ""
		}
	}
	if !blockedSuffix || !blockedBare || !allowed {
		t.Fatalf("unexpected events: %+v", queryEvents)
	}
}
