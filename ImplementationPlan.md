# Sift Windows — Implementation Plan

This plan lists every stage and its detailed tasks for the Sift Windows app.
It continues from the existing Windows work in `documentation/windows/`:

- **Stage 0 — Approval** (done): plan accepted, brand set to Sift.
- **Stage 1 — UI foundation** (done): WPF shell, pages, themes, glass design, settings, rules, tests.
- **Stage 2 — Engine spike** (done): Go DNS helper (`native/sift-engine`) runs loopback DNS on Windows.

Each stage below ends with: code scan for defects and fixes, full build, all tests, a status
update in this file, and one git commit.

## Not in this plan

These need an administrator test VM or a separate approval, so they are not started here:

- System DNS change, Windows service, UAC install and uninstall, reboot recovery.
- Windows Filtering Platform firewall (per-app and port rules).
- WebView2 in-app browser, HTTPS filtering, Proxy/VPN, Tailscale modules.
- Filter list download and compilation, GeoIP database, installer signing.

The app keeps honest labels for all of the above. No status is faked.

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


---

## Stage results

| Stage | Commit | Checks |
|---|---|---|
| 3 Local engine connection | `25047979` | Debug build 0 warnings; Go tests pass; Core 61 pass; UI 10 pass |
| 4 Live logs and statistics | `4b602499` | Debug build 0 warnings; Core 71 pass (real UDP DNS + helper); UI 11 pass |
| 5 Live settings, rule sync, DNS ping | `3bea9cd4` | Debug build 0 warnings; Core 79 pass; UI 12 pass; Go tests pass |
| 6 Hardening and release build | this commit | Debug and Release build 0 warnings; Release publish to `build/sift-win`; Core 79 pass (Debug + Release); UI 12 pass (Debug + Release, opens real app window); Go tests pass |

Notes:
- Tests that need `sift-engine.exe` find it at `native/sift-engine/bin/sift-engine.exe` (gitignored, built with `go build`). Without it, those tests return early and the app shows an honest engine error.
- Logs and statistics are in memory for the current local test session only. No file log is written.
- Query counts are session counts. "Today" and "All time" labels use the same session numbers in this build.
- No helper process is left running after stop or app exit (checked).
