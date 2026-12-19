# Windows Version — Local Test Build

**Status: local test mode works. The Go DNS engine runs on `127.0.0.1:53053` after you click Start local test. System DNS is not changed and no Windows service is installed. Branding: "Sift".**

Stages 3 to 6 of the Windows implementation plan are done: local engine control,
live query logs and statistics from real events, live reload on rule and DNS setting
changes, real DNS latency ping, and the Release build. See
[`../../ImplementationPlan.md`](../../ImplementationPlan.md) for every task and status.
Not included: system DNS/service, WFP firewall, WebView2 browser, HTTPS filter,
filter list download, GeoIP, signed installer.

The plan was approved with defaults: WPF on .NET 10 (C#), Windows 11 x64 primary with Windows 10 22H2 x64 best-effort, neutral placeholder brand until permission is confirmed, English first (Vietnamese planned), no app-specific endpoint calls without approval.

See [`STAGE1_REPORT.md`](STAGE1_REPORT.md) for what Stage 1 contains, how to run it, what was verified, and what is still missing.

| File | Purpose |
|---|---|
| [`STAGE1_REPORT.md`](STAGE1_REPORT.md) | Stage 1 deliverables, run instructions, test record, gaps, next stage |
| [`STAGE2_SPIKE_RESULT.md`](STAGE2_SPIKE_RESULT.md) | Stage 2 Go DNS engine Windows spike: port fixes, headless loopback helper, test results |
| [`WINDOWS_PLAN.md`](WINDOWS_PLAN.md) | Recommended framework, backend reuse and gaps, Windows UI/UX plan, accessibility, architecture, stages, tests, risks |
| [`FEATURE_INVENTORY.md`](FEATURE_INVENTORY.md) | Complete feature and screen inventory from screenshots, walkthrough, and Android source; permissions map; visual tokens |
| [`SCREEN_MAP.md`](SCREEN_MAP.md) | Navigation tree, sub-flows, wide-screen behavior, Windows interaction mapping |
| [`ASSUMPTIONS.md`](ASSUMPTIONS.md) | Assumptions, missing information, proposed defaults, and approval checklist |
| [`screenshots/`](screenshots/) | Windows reference captures (Stage 1 is only a partial set) |

## Quick start

```powershell
# 1. Build the Go helper (needed by Start local test)
cd native/sift-engine; go build -o bin/sift-engine.exe .; cd ../..

# 2. Build and test the Windows app
dotnet build Sift.slnx
dotnet test tests/Sift.Core.Tests/Sift.Core.Tests.csproj
dotnet test tests/Sift.Ui.Tests/Sift.Ui.Tests.csproj   # FlaUI tests; opens the app window
dotnet run --project src/Sift.Desktop
```

The app finds the helper at `native/sift-engine/bin/sift-engine.exe`, next to `Sift.exe`,
or from the `SIFT_ENGINE_PATH` environment variable. Without the helper, Start local test
shows an honest engine error.

To test blocking: add a Blocklist rule (for example `doubleclick.net`), click
**Start local test** on Home, then run `nslookup -port=53053 doubleclick.net 127.0.0.1`.
Logs, Home widgets and Statistics show real session data. Logs are in memory only.

## Free VPN servers (Proxy & VPN)

Open Settings > **Proxy & VPN**, or set the secondary tab to **Proxy**. Sift downloads the live
list of free public VPN Gate servers (University of Tsukuba), saves scan results in
`%LOCALAPPDATA%\Sift\vpn-servers.json`, and shows real attributes: country, host, score,
speed, sessions, uptime, users, traffic, protocols, logging policy, operator, and scan result.
**Scan all** sends a real TCP 443 connect and ICMP ping to each server.

**Connect** uses the Windows built-in L2TP/IPsec client with a temporary per-user profile
(username `vpn`, password `vpn`, PSK `vpn`, full tunnel). No administrator prompt is needed.
After connect, Sift sends a fresh HTTPS request to check internet access and compares the
public exit IP with the direct IP. The status card shows Internet OK and the exit IP only when
the check succeeds. Disconnect and app exit remove the temporary profile and its routes.
Only servers that advertise L2TP/IPsec can connect with the Windows client.

Note: this PC needed the hidden `WAN Miniport (IP)` device re-scanned once to restore its
TCP/IPv4 binding before L2TP could assign an IP address (RAS error 720). If another PC shows
error 720, repair that miniport in Device Manager.

## Source layout

```text
Sift.slnx
├─ src/Sift.Core/            models, settings, rules, ML exceptions, VPN Gate catalog/parser/scanner, JSON stores
├─ src/Sift.Desktop/         WPF app: themes, views (DataTemplates), view-models, theme manager, VPN tunnel service
├─ tests/Sift.Core.Tests/    xUnit tests (86 passing, includes loopback DNS and VPN scanner tests)
├─ tests/Sift.Ui.Tests/      FlaUI UI tests (15 passing; launch Sift.exe with a temp data folder)
└─ native/sift-engine/     Go DNS engine helper (loopback only, -control-stdin stop control)
```

## Recommendation in one minute

- **Framework:** WPF on .NET 10 (C#), with custom Material 3 styles, MVVM, SQLite, WebView2, and a Windows service/helper for real DNS filtering.
- **Why:** best fit on this machine for Windows 10/11, high-fidelity custom Material 3 UI, per-monitor DPI, keyboard and screen-reader support, and native service/tray/firewall integration.
- **Backend:** reuse the Go DNS engine through a Windows helper if the Stage 2 build spike passes. Port the pure-Kotlin ML classifier to C# with parity tests. Do not claim system protection until the service, DNS changes, and tests are real.
- **Hard limit:** Android’s `VpnService`, root/iptables mode, per-app UID firewall, APK updater, widgets, Quick Settings tile, and Tasker integration have no direct Windows equivalents. These will be mapped or documented as partial/unavailable, not faked.

## Existing reference material

- [`../INVENTORY.md`](../INVENTORY.md) — emulator exploration inventory
- [`../TEST_CHECKLIST.md`](../TEST_CHECKLIST.md) — simulation coverage checklist
- [`../ASSUMPTIONS_LIMITATIONS.md`](../ASSUMPTIONS_LIMITATIONS.md) — simulation limits
- [`../screenshots/`](../screenshots/) — 54 emulator screenshots
- [`../walkthrough/INDEX.md`](../walkthrough/INDEX.md) — recording and timestamps
- [`../simulation/`](../simulation/) — browser-based UI simulation (reference only; not the Windows product)
