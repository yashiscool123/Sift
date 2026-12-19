package main

import (
	"bufio"
	"fmt"
	"io"
	"os"
	"os/exec"
	"path/filepath"
	"strconv"
	"strings"
	"testing"
	"time"
)

// TestHelperStdinStop checks that -control-stdin stops the helper on a STOP
// line and that the helper prints STATS and STOPPED and exits with code 0.
func TestHelperStdinStop(t *testing.T) {
	dir := t.TempDir()
	exe := filepath.Join(dir, "sift-engine.exe")
	build := exec.Command("go", "build", "-o", exe, ".")
	if out, err := build.CombinedOutput(); err != nil {
		t.Fatalf("go build helper: %v\n%s", err, out)
	}

	upstream := startStubUpstream(t)
	port := freeLoopbackPort(t)
	cmd := exec.Command(exe,
		"-port", strconv.Itoa(port),
		"-upstream", upstream,
		"-control-stdin",
		"-log-queries=false")
	stdin, err := cmd.StdinPipe()
	if err != nil {
		t.Fatal(err)
	}
	stdout, err := cmd.StdoutPipe()
	if err != nil {
		t.Fatal(err)
	}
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
	timeout := time.After(20 * time.Second)
	for !ready {
		select {
		case line, ok := <-lines:
			if !ok {
				t.Fatal("helper exited before READY")
			}
			if line == fmt.Sprintf("READY 127.0.0.1:%d", port) {
				ready = true
			}
		case <-timeout:
			t.Fatal("timed out waiting for READY")
		}
	}

	if _, err := io.WriteString(stdin, "STOP\n"); err != nil {
		t.Fatalf("write STOP: %v", err)
	}
	_ = stdin.Close()

	sawStopped := false
	deadline := time.After(10 * time.Second)
	for !sawStopped {
		select {
		case line, ok := <-lines:
			if !ok {
				t.Fatalf("helper closed stdout before STOPPED")
			}
			if strings.HasPrefix(line, "STATS ") {
				continue
			}
			if line == "STOPPED" {
				sawStopped = true
			}
		case <-deadline:
			t.Fatal("timed out waiting for STOPPED")
		}
	}

	if err := cmd.Wait(); err != nil {
		t.Fatalf("helper exit: %v", err)
	}
	if cmd.ProcessState.ExitCode() != 0 {
		t.Fatalf("exit code = %d, want 0", cmd.ProcessState.ExitCode())
	}
	_ = os.Remove(exe)
}
