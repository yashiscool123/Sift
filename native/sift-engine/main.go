// Command sift-engine is the Stage 2 headless spike for the Go DNS
// engine on Windows. It serves loopback DNS only (127.0.0.1 / ::1) and
// changes no system settings.
package main

import (
	"bufio"
	"encoding/json"
	"flag"
	"fmt"
	"io"
	"log"
	"net"
	"os"
	"os/signal"
	"strings"
	"sync"
	"sync/atomic"

	tunnel "github.com/nqmgaming/blockads-tunnel"
)

type queryEvent struct {
	Domain    string `json:"domain"`
	Blocked   bool   `json:"blocked"`
	QType     int    `json:"qtype"`
	Ms        int64  `json:"ms"`
	App       string `json:"app"`
	IP        string `json:"ip"`
	BlockedBy string `json:"blockedBy"`
}

type mlEvent struct {
	Domain   string  `json:"domain"`
	Blocked  bool    `json:"blocked"`
	Category string  `json:"category"`
	Score    int     `json:"score"`
	Micros   float64 `json:"micros"`
}

var stdoutMu sync.Mutex

type logCallback struct {
	enabled atomic.Bool
}

func (l *logCallback) OnDNSQuery(domain string, blocked bool, queryType int, responseTimeMs int64, appName string, resolvedIP string, blockedBy string) {
	if !l.enabled.Load() {
		return
	}
	line, err := json.Marshal(queryEvent{domain, blocked, queryType, responseTimeMs, appName, resolvedIP, blockedBy})
	if err != nil {
		return
	}
	stdoutMu.Lock()
	fmt.Printf("QUERY %s\n", line)
	stdoutMu.Unlock()
}

func printMLEvent(domain, category string, score int, micros float64, blocked bool) {
	line, err := json.Marshal(mlEvent{domain, blocked, category, score, micros})
	if err != nil {
		return
	}
	stdoutMu.Lock()
	fmt.Printf("ML %s\n", line)
	stdoutMu.Unlock()
}

func isLoopback(host string) bool {
	if host == "" || strings.EqualFold(host, "localhost") {
		return true
	}
	ip := net.ParseIP(host)
	return ip != nil && ip.IsLoopback()
}

func main() {
	host := flag.String("host", "127.0.0.1", "listen address (loopback only)")
	port := flag.Int("port", 53053, "listen port on the loopback address")
	upstream := flag.String("upstream", "1.1.1.1", "upstream DNS server (host or host:port)")
	fallback := flag.String("fallback", "", "fallback DNS server (optional)")
	protocol := flag.String("protocol", "PLAIN", "PLAIN, DOH, DOT, DOQ, ODOH or DOH3")
	dohURL := flag.String("doh-url", "", "DoH/DoQ/DoH3/ODoH endpoint URL")
	odohRelay := flag.String("odoh-relay", "", "ODoH relay URL")
	safeSearch := flag.Bool("safe-search", false, "rewrite search engine hosts to enforce SafeSearch")
	youtubeRestricted := flag.Bool("youtube-restricted", false, "rewrite YouTube hosts for Restricted Mode")
	preferredIP := flag.String("preferred-ip", "auto", "auto, ipv4 or ipv6")
	excludeLan := flag.Bool("exclude-lan", false, "allow local and LAN names without custom or ML blocking")
	mlEnabled := flag.Bool("ml-enabled", false, "run the live ML domain classifier")
	mlPaused := flag.Bool("ml-paused", false, "pause live ML blocking (metrics and exceptions still load)")
	response := flag.String("response", "CUSTOM_IP", "blocked answer: CUSTOM_IP, NXDOMAIN or REFUSED")
	rulesPath := flag.String("rules", "", "Sift domain rules file")
	triePaths := flag.String("trie", "", "compiled ad filter .trie paths, comma separated")
	bloomPaths := flag.String("bloom", "", "compiled ad filter .bloom paths, comma separated")
	logQueries := flag.Bool("log-queries", true, "print QUERY JSON lines for answered queries")
	engineLogs := flag.Bool("engine-logs", false, "print engine logs to stderr")
	controlStdin := flag.Bool("control-stdin", false, "stop on STOP line or EOF from stdin")
	compileInput := flag.String("compile-input", "", "compile a raw filter list file to trie and bloom")
	compileTrie := flag.String("compile-trie", "", "output .trie path for -compile-input")
	compileBloom := flag.String("compile-bloom", "", "output .bloom path for -compile-input")
	proxyConfig, proxyProtocol, proxyListen := addProxyFlags()
	flag.Parse()
	if strings.TrimSpace(*proxyConfig) != "" {
		if strings.TrimSpace(*proxyProtocol) == "" {
			fmt.Fprintln(os.Stderr, "-proxy-protocol is required with -proxy-config")
			os.Exit(2)
		}
		os.Exit(runProxyMode(*proxyConfig, *proxyProtocol, *proxyListen))
	}

	if *compileInput != "" {
		if *compileTrie == "" || *compileBloom == "" {
			fmt.Fprintln(os.Stderr, "compile error: -compile-trie and -compile-bloom are required")
			os.Exit(2)
		}
		n, err := tunnel.CompileFilterList(*compileInput, *compileTrie, *compileBloom)
		if err != nil {
			fmt.Fprintf(os.Stderr, "COMPILE ERROR %v\n", err)
			os.Exit(1)
		}
		fmt.Printf("COMPILED rules=%d\n", n)
		return
	}

	if !isLoopback(*host) {
		fmt.Fprintln(os.Stderr, "refusing to listen on a non-loopback address; this spike is loopback only")
		os.Exit(2)
	}
	if *port < 1 || *port > 65535 {
		fmt.Fprintf(os.Stderr, "invalid port %d\n", *port)
		os.Exit(2)
	}
	if !*engineLogs {
		log.SetOutput(io.Discard)
	}

	checker := newRuleChecker()
	checker.setExcludeLan(*excludeLan)
	checker.setML(*mlEnabled && !*mlPaused, *mlPaused, printMLEvent)
	if *rulesPath != "" {
		loaded, skipped, err := checker.loadRules(*rulesPath)
		if err != nil {
			fmt.Fprintf(os.Stderr, "cannot read rules file: %v\n", err)
			os.Exit(2)
		}
		fmt.Printf("RULES loaded=%d skipped=%d\n", loaded, len(skipped))
		for _, s := range skipped {
			fmt.Fprintf(os.Stderr, "rules: skipped %s\n", s)
		}
	}

	engine := tunnel.NewEngine()
	engine.SetDNS(*protocol, *upstream, *fallback, *dohURL)
	if *odohRelay != "" {
		engine.SetODoHRelay(*odohRelay)
	}
	engine.SetSafeSearch(*safeSearch)
	engine.SetYouTubeRestricted(*youtubeRestricted)
	engine.SetPreferredIPType(*preferredIP)
	engine.SetBlockResponseType(*response)
	engine.SetDomainChecker(checker)
	if *triePaths != "" || *bloomPaths != "" {
		engine.SetTries(*triePaths, "", *bloomPaths, "")
	}
	logs := &logCallback{}
	logs.enabled.Store(*logQueries)
	engine.SetLogCallback(logs)

	if err := engine.StartStandalone(*port); err != nil {
		fmt.Fprintf(os.Stderr, "ENGINE ERROR %v\n", err)
		os.Exit(1)
	}
	fmt.Printf("READY %s:%d\n", *host, *port)

	sig := make(chan os.Signal, 1)
	signal.Notify(sig, os.Interrupt)
	control := make(chan struct{}, 1)
	if *controlStdin {
		go func() {
			scanner := bufio.NewScanner(os.Stdin)
			for scanner.Scan() {
				if strings.EqualFold(strings.TrimSpace(scanner.Text()), "STOP") {
					break
				}
			}
			control <- struct{}{}
		}()
	}
	select {
	case <-sig:
	case <-control:
	}

	engine.Stop()
	fmt.Printf("STATS %s\n", engine.GetStats())
	fmt.Println("STOPPED")
}
