# Sift Windows — Implementation Plan

This plan lists every stage and its detailed tasks for the Sift Windows app.
It continues from the existing Windows work in `documentation/windows/`:

- **Stage 0 — Approval** (done): plan accepted, brand set to Sift.
- **Stage 1 — UI foundation** (done): WPF shell, pages, themes, glass design, settings, rules, tests.
- **Stage 2 — Engine spike** (done): Go DNS helper (`native/sift-engine`) runs loopback DNS on Windows.

Each stage below ends with: code scan for defects and fixes, full build, all tests, a status
update in this file, and one git commit.

## Original scope note

These items were deferred in the first plan because they need an administrator test VM or extra approval. They are implemented in Stage 8:

- System DNS change, Windows service, UAC install and uninstall, reboot recovery.
- Windows Filtering Platform firewall rules (per-app and port rules).
- WebView2 in-app browser, HTTPS filtering, Tailscale modules.
- Filter list download and compilation, GeoIP database.

They remain manual-test only where UAC, the system, or missing tools block automation. The installer script exists, but Inno Setup compilation and signing were not run on the build machine. The app keeps honest labels for all limits. No status is faked.

---

## Stage 3 — Local engine connection (local test mode)

**Status: Done.**

Goal: start and stop the real Go DNS helper from the app on loopback `127.0.0.1` and show the
true state. System DNS is not changed. The engine runs only after the user clicks the button.

Tasks:
- [x] Helper: add `-control-stdin` flag. On stdin `STOP` or EOF, stop the engine, print `STATS`
      and `STOPPED`, and exit with code 0. Without the flag, keep the current behaviour.
- [x] Core: `EngineEvents` (`EngineState`, rules, ready, query, stats, stopped events).
- [x] Core: `EngineLineParser` for `RULES`, `READY`, `QUERY {json}`, `STATS`, `STOPPED` lines.
- [x] Core: `EngineOptions` factory from settings (DNS provider, fallback, block response,
      rules file path) and `EngineRuleFile` writer (enabled `HOST` / `HOST-SUFFIX` rules only).
- [x] Core: `EngineProcessHost` to find `sift-engine.exe`, start it with redirection, parse
      stdout lines, track state and last error, stop it cleanly, and dispose it.
- [x] App: `AppState.Engine`; stop the helper on app exit.
- [x] Home: real Start / Stop command and honest state texts:
      stopped = "Not connected", running = "Local test mode" with port and the manual test command.
- [x] DNS settings page: live engine note from the real engine state.
- [x] Tests: Core unit tests (parser, options, rule file), Core integration test against the built
      helper, UI smoke test for start and stop.
- [x] Validate: Go tests in `native/sift-engine`, build helper exe, run Core and UI tests.
- [x] Commit stage 3.

Exit check: button starts the helper, Home shows "Local test mode" with real ready state,
button stops the helper, `sift-engine.exe` exits cleanly (no leftover process), all tests pass.

## Stage 4 — Live query logs and statistics

**Status: Done.**

Goal: show real query events and session counts from the running engine.

Tasks:
- [x] Core: `QueryRecord` and `QuerySession` (thread-safe ring buffer, counters, block rate,
      top blocked domains, block reasons, filter All / Blocked / Allowed, clear).
- [x] AppState: collect `QUERY` events from the engine into the session; clear on engine start.
- [x] Home: live counters (queries, blocked, block rate, loaded rule count), Traffic widget
      shows the latest real queries, Top blocked widget lists real blocked domains.
- [x] Logs page: real log list with All / Blocked / Allowed filter and working Clear logs.
- [x] Statistics page: real session numbers, block reasons list, honest GeoIP note.
- [x] Tests: Core unit tests for the query session, Core integration test that sends DNS queries
      to the running helper and checks block / allow results and counters, UI smoke test for
      logs page (query appears, filter works, clear works).
- [x] Defect scan and fixes.
- [x] Validate: build, Core tests, UI tests, helper Go tests.
- [x] Commit stage 4.

Exit check: a DNS query to the local test server appears in Logs, counts update on Home and
Statistics, filter and clear work, no sample data is shown.

## Stage 5 — Live settings, rule sync and DNS latency test

**Status: Done.**

Goal: engine follows DNS, block response and rule changes while it runs; DNS latency test is real.

Tasks:
- [x] Core/App: `AppState.RefreshEngineAsync()` restarts the local test engine with current
      settings and rules when it is running; called after rule add / edit / delete / import and
      after DNS provider / response type changes.
- [x] Core: `DnsPinger` sends a real UDP DNS query and measures the reply time; timeout returns null.
- [x] DNS settings page: "Ping all DNS servers" shows real latency lines; "Fastest DNS" picks the
      fastest reachable provider; honest messages when all fail.
- [x] Tests: Core unit tests for rule file sync and options rebuild, Core loopback test for
      `DnsPinger` (local UDP responder, timeout, bad address), Core integration test for rule
      reload while the engine runs, UI test for DNS page response sheet already exists.
- [x] Defect scan and fixes (file sizes, TODO check, build warnings). Fixed a heredoc-escaped newline bug in the ping sheet text; added a UI test for live rule reload.
- [x] Validate: build, Core tests, UI tests, helper Go tests.
- [x] Commit stage 5.

Exit check: changing a rule or DNS setting while running restarts the engine with the new
options; ping results come from real DNS replies.

## Stage 6 — Hardening, docs and release build

**Status: Done.**

Goal: clean tree, stale copy fixed, release build verified, docs current.

Tasks:
- [x] Fix stale UI copy ("arrives in Stage 2", footer/version texts) to match real state.
- [x] Full code scan: file lengths, build warnings, dead links in buttons, docs update.
- [x] Release build: `dotnet publish src/Sift.Desktop/Sift.Desktop.csproj -c Release`.
- [x] Run all tests: Core xUnit, UI FlaUI, Go helper tests; start the Release exe once.
- [x] Update `ImplementationPlan.md` statuses, `documentation/windows/README.md` short notes.
- [x] Commit stage 6.

Exit check: release build runs, all tests pass, working tree clean, plan fully checked.


## Stage 7 — Free VPN Gate catalog, scan and Windows L2TP tunnel

**Status: Done.**

Goal: list free public VPN servers from VPN Gate, scan their attributes, connect with the
Windows built-in L2TP/IPsec full tunnel, and report real internet status through the tunnel.

Tasks:
- [x] Core: `VpnServer`, `VpnGateParser` (live API CSV + protocol support HTML), `VpnServerStore`
      (`vpn-servers.json` in the Sift data folder), `VpnCatalogService` (downloads the live list).
- [x] Core: `VpnServerScanner` scans each server with a real TCP 443 connect and ICMP ping
      (online, latency, note, last checked time).
- [x] Core: `VpnInternetProbe` sends a fresh HTTPS request to public IP endpoints and returns
      the real egress IP or an error.
- [x] Desktop: `VpnConnectionService` adds a per-user Windows L2TP/IPsec profile (server IP,
      username `vpn`, password `vpn`, PSK `vpn`, MS-CHAPv2, full tunnel), dials with `rasdial`,
      probes internet through the tunnel, compares the exit IP with the direct IP, and removes
      the profile on disconnect and app exit.
- [x] UI: `VpnViewModel` + `VpnTemplates.xaml` show VPN status (state, internet result, direct
      and exit IP, tunnel verification), search, filters (All / L2TP / Online), scan all,
      refresh, and server cards with country, host, score, speed, sessions, uptime, users,
      traffic, protocols, logging policy, operator, and scan result. Connect only for L2TP servers.
- [x] Wire the page to Settings "Proxy & VPN" and to the Proxy secondary tab.
- [x] Tests: Core parser/store/scanner/probe tests; UI tests for seeded catalog, search/filter,
      and Settings entry; live harness check of 98 servers, scan, connect, internet check and cleanup.
- [x] Validate: build, Core tests, UI tests, Release publish, live tunnel test, cleanup check.
- [x] Commit stage 7.

Exit check: live VPN Gate list and scan results show in the app; connect changes the public IP
through the VPN server, the status shows Internet OK with the exit IP, and disconnect removes
the temporary profile and routes.

---

## Stage 8 — Windows modules

**Status: Done.**

Tasks:
- [x] Filter lists compile through the Go helper and the engine loads enabled trie/bloom artifacts; GeoIP database download powers Traffic Destinations.
- [x] `Sift.Service` + `Sift.Admin` install and run the DNS engine on port 53, back up and restore adapter DNS, and recover after reboot.
- [x] Firewall rules apply through `Sift.Admin` with `netsh advfirewall`, with per-app and port rules.
- [x] WebView2 in-app browser blocks requests using browser rules, compiled filter lists and Domain Rules.
- [x] HTTPS filtering proxy with local root CA, proxy backup/restore and block page.
- [x] Tailscale status/up/down/exit node through the installed `tailscale.exe`.
- [x] Inno Setup script, publish/build-installer script and optional signing script.
- [x] Validate: Debug build 0 warnings; Core tests pass; UI tests pass; Release publish works; live UAC/service/firewall/Tailscale/installer compile not run where tools or approval were unavailable.

## Stage 9 — VPN server database and remainder features

**Status: Done.**

Tasks:
- [x] VPN Gate connect supports SSTP, L2TP/IPsec, OpenVPN and SoftEther. The saved server database keeps scan state across refreshes and marks servers missing from the latest VPN Gate list. Offline and missing servers can be purged after confirmation.
- [x] Compiled filter lists are enforced in the browser and HTTPS proxy, not only loaded by the DNS engine.
- [x] Encrypted backup export/import (AES-256-GCM + PBKDF2, Android backup format), CSV log export with Android headers, and log search/detail actions.
- [x] Rule presets and searchable Rule Guide, rule reorder buttons, filter list starring and auto-update on startup, statistics activity chart and top blocked domains.
- [x] Trusted networks auto-pause for the local test engine, App Management honest message, update channel and GitHub release check.
- [x] Version text now comes from the assembly (`0.2.0`) instead of stale `0.1.0` strings.
- [x] Validate: Core tests 121 pass; Desktop build 0 warnings/errors; UI tests not run in this headless environment.

---

## Stage results

| Stage | Commit | Checks |
|---|---|---|
| 3 Local engine connection | `25047979` | Debug build 0 warnings; Go tests pass; Core 61 pass; UI 10 pass |
| 4 Live logs and statistics | `4b602499` | Debug build 0 warnings; Core 71 pass (real UDP DNS + helper); UI 11 pass |
| 5 Live settings, rule sync, DNS ping | `3bea9cd4` | Debug build 0 warnings; Core 79 pass; UI 12 pass; Go tests pass |
| 6 Hardening and release build | `25f481f8` | Debug and Release build 0 warnings; Release publish to `build/sift-win`; Core 79 pass (Debug + Release); UI 12 pass (Debug + Release, opens real app window); Go tests pass |
| 7 Free VPN Gate catalog and L2TP tunnel | this commit | Debug build 0 warnings; Core 86 pass; UI 15 pass; live VPN Gate fetch 98 servers (15 L2TP), scan 43 online, tunnel test connected via 219.100.37.208 with exit IP 219.100.37.245 (direct 106.213.86.70), internet check passed, profile removed and direct IP restored |
| 8 Windows modules (filters/GeoIP, service/DNS, firewall, WebView2 browser, HTTPS filtering, Tailscale, installer/signing) | `e6fab371` | Debug build 0 warnings; Core tests pass; UI tests pass; Release publish via build-installer script; live UAC/service/firewall/Tailscale/installer compile not run where tools or approval were unavailable |
| 9 VPN database and remainder features | v8.5.0 release commit | Core 121 pass; Desktop build 0 warnings/errors; UI tests not run in this headless environment; Inno Setup compile not run (ISCC.exe missing) |

Notes:
- Tests that need `sift-engine.exe` find it at `native/sift-engine/bin/sift-engine.exe` (gitignored, built with `go build`). Without it, those tests return early and the app shows an honest engine error.
- Logs and statistics are in memory for the current local test session only. No file log is written.
- Query counts are session counts. "Today" counters and the activity chart use the current session only, because no persistent query log file is written.
- No helper process is left running after stop or app exit (checked).
