# Stage 2 — Go DNS Engine Windows Spike Result

**Status: PASS (19 December 2026). The engine builds and runs headless on Windows on loopback. It is not wired into the app yet.**

Toolchain: Go 1.27.4 windows/amd64, module `tunnel` (`github.com/nqmgaming/blockads-tunnel`, `go 1.26.11`). Brand stays the placeholder **Sift**.

## 1. What was tested

| Item | Result |
|---|---|
| `go build ./...` in `tunnel/` for Windows | Before: failed on `internal/bloom` (`unix.Mmap`). After the port fixes below: passes |
| Cross-compile after the changes: `GOOS=android GOARCH=arm64`, `GOOS=linux GOARCH=amd64`, `GOOS=windows GOARCH=amd64` | All three pass |
| New helper `native/sift-engine` builds `sift-engine.exe` | Passes (about 21 MB, debug symbols not stripped) |
| Helper runs headless on 127.0.0.1 high port | Passes; prints `READY 127.0.0.1:<port>` |
| Loopback UDP and TCP queries answered | Passes |
| Rule block (custom rule) returns `0.0.0.0` for A and `::` for AAAA | Passes |
| Compiled filter list (trie + bloom) blocks domain and subdomain | Passes |
| Allow rule (PASS) overrides a block rule and a filter list entry | Passes |
| Allowed domain is forwarded to the upstream DNS server | Passes (stub upstream and real 1.1.1.1) |
| Block response types `CUSTOM_IP`, `NXDOMAIN`, `REFUSED` | Passes |
| Query log callback (domain, blocked, qtype, ms, blockedBy) and stats (total, blocked) | Passes |
| Real upstream `1.1.1.1` from this PC | Passes: `example.com` returned real A records (104.20.23.154, 172.66.147.243); `doubleclick.net` and `ads.example.com` returned `0.0.0.0` |

No system DNS setting, firewall rule, route or service was changed. The helper refuses to listen on any non-loopback address.

## 2. Windows port fixes in `tunnel/`

Only four small changes were needed. The Android code path is unchanged.

1. **New package `tunnel/internal/filemap`** with `Map`, `Unmap` and `MapRegion`:
   - `filemap_unix.go` (`!windows`): the original `unix.Mmap` / `unix.Munmap` calls, including page-aligned region mapping.
   - `filemap_windows.go` (`windows`): reads the file or region into memory (no mmap on Windows). Filter files are small enough for RAM.
2. **`internal/bloom/bloom.go` and `internal/trie/trie.go`** now call `filemap.Map` / `filemap.Unmap` instead of `unix.Mmap` / `unix.Munmap`.
3. **`engine_blocklist.go`**: `mmapFd` now calls `filemap.MapRegion`.
4. **New `fd_dup_other.go` / `fd_dup_windows.go`** with `dupTunFd(fd)`:
   - Unix: `syscall.Dup` + `syscall.SetNonblock` (same as before).
   - Windows: returns an error, because the TUN entry points (`Start`, `StartFull`) are Android-only. Windows uses `StartStandalone`.

## 3. New headless helper: `native/sift-engine/`

Go module `github.com/nqmgaming/sift-engine` with a local `replace` to `../../tunnel` (and the same `gvisor` / `ovpn` replaces as the tunnel module).

| File | Purpose |
|---|---|
| `main.go` | CLI: `-port`, `-upstream`, `-fallback`, `-protocol`, `-response`, `-rules`, `-trie`, `-bloom`, `-log-queries`, `-engine-logs`. Starts `Engine.StartStandalone`, prints `READY`, prints `QUERY {json}` per query, stops on Ctrl+C |
| `rules.go` | In-memory `DomainChecker` for Sift rule lines: `HOST` / `HOST-SUFFIX` with `REJECT`, `REJECT-DROP` (block) or `PASS`, `PASS-RULE`, `DIRECT` (allow); bare domain = suffix block. Allow wins over block. Unsupported types or policies are skipped and counted |
| `dnsprobe/main.go` | Small probe tool: `dnsprobe -server 127.0.0.1:53053 [-net udp|tcp] [-type A|AAAA] name...` |
| `spike_test.go` | In-process engine tests: UDP/TCP, rules, trie+bloom, allow override, response modes, logs, stats |
| `helper_process_test.go` | Builds the real `.exe`, starts it headless on loopback, queries it over UDP and TCP, reads its stdout |

Build and test:

```powershell
cd native/sift-engine
go build -o bin/sift-engine.exe .
go build -o bin/dnsprobe.exe ./dnsprobe
go test ./...
```

Manual run used for the real-upstream check:

```powershell
bin\sift-engine.exe -port 53053 -upstream 1.1.1.1 -rules rules.txt -response CUSTOM_IP
bin\dnsprobe.exe -server 127.0.0.1:53053 doubleclick.net example.com
```

`go test ./...` result: `PASS` — `TestRuleCheckerParsing`, `TestStandaloneLoopbackUDPAndTCP`, `TestBlockResponseModes` (CUSTOM_IP, NXDOMAIN, REFUSED), `TestHelperProcessLoopback`. `go vet ./...` is clean.

## 4. Behaviour seen during the spike (important for app wiring)

- **Allowed queries log an empty IP.** In standalone mode the engine's log callback sends `resolvedIP = ""` for forwarded queries (`standaloneForward`). The DNS answer itself is correct. The app Logs screen must not expect the IP from the callback unless the engine is extended.
- **App name is `RootProxy`.** On Windows there is no UID resolver, so every log event has `app = RootProxy`. Per-app firewall and per-app rules cannot work this way; list them as Windows gaps unless a Windows mechanism is added.
- **`getStats` works**: JSON `{"total":...,"blocked":...}`, reset on each `StartStandalone`.
- **Both loopback families are bound**: `127.0.0.1:port` and `[::1]:port`; a failed IPv6 bind is only logged.
- **`StartStandalone` needs a free port**; the app must pick one (or use a fixed high port) and handle bind errors.
- **Blocked AAAA in CUSTOM_IP mode returns `::`**; blocked A returns `0.0.0.0`.
- **Rule path and filter-list path both work on Windows**: `SetDomainChecker` (custom rules) and `CompileFilterList` → `SetTries` (trie + bloom, loaded with the new Windows file reader).

## 5. Not covered by this spike

- No app wiring: Sift still shows "Not connected" and changes nothing. IPC (named pipe), process lifetime, service, tray and UI status come next.
- Only `PLAIN` upstream protocol was tested. `DOH`, `DOT`, `DOQ`, `ODOH`, `DOH3` were not exercised.
- SafeSearch and YouTube restricted mode, ruleset config (`SetRulesetConfig`), DoH blocklist, GeoIP, firewall, MITM/HTTPS filtering, proxy/VPN/Tailscale paths were not exercised on Windows.
- Filter list download/compile pipeline, upstream filter list licenses and caching are not started.
- The helper has no authentication or control channel yet. It listens on loopback only.
- The Windows file reader loads whole filter files into memory; memory use for large filter lists was not measured.

## 6. Next move (not started)

Wire the helper into Sift as a local test mode: start it as a child process on a free loopback port, send status/stats/queries over a local-only authenticated channel, show real query logs and stats, and keep the status as "Local test mode" until Stage 3 connects system DNS.
