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

**Connect** picks the first protocol the server offers that this PC can use:
- **MS-SSTP** or **L2TP/IPsec** through the built-in Windows VPN client (username `vpn`, password `vpn`; L2TP uses PSK `vpn`; full tunnel). SSTP uses the server `.opengw.net` host name. No extra client is needed.
- **OpenVPN** through `openvpn.exe` when installed (or set `SIFT_OPENVPN_PATH`). Sift writes the server profile from the VPN Gate catalog, adds full-tunnel routing, and runs OpenVPN.
- **SoftEther SSL-VPN** through the SoftEther VPN Client `vpncmd.exe` when installed (or set `SIFT_VPNCMD_PATH`).

After connect, Sift sends a fresh HTTPS request to check internet access and compares the
public exit IP with the direct IP. The status card shows Internet OK and the exit IP only when
the check succeeds. Disconnect and app exit remove temporary profiles, accounts and routes.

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

## Stage 8 Windows feature modules

The following Windows equivalents are implemented in the app:

- **Filter lists and GeoIP**: Filter page downloads recommended or custom lists, compiles them with the Go helper (`sift-engine.exe -compile-input`), stores trie and bloom artifacts, and the engine loads enabled artifacts (`-trie`, `-bloom`). Settings > GeoIP Database downloads the sapics/ip-location-db IPv4 CSV and saves a compact binary database used by Statistics > Traffic Destinations. Recommended source: sapics/ip-location-db (PDDL 1.0).
- **System protection (`Sift.Service` + `Sift.Admin`)**: Settings > System protection installs the `SiftProtection` Windows service with UAC approval. The service runs `sift-engine.exe` on 127.0.0.1:53 (or the configured port), backs up active physical adapter IPv4 DNS, sets loopback DNS, and restarts the engine if it stops. Stop, disable or uninstall restores the saved DNS. On Windows shutdown the service keeps the DNS backup so the auto-start service reapplies loopback DNS after reboot. Built-in DoH apps can bypass system DNS.
- **Firewall**: Firewall tab lists installed apps from the registry and lets you add outbound per-app Block rules, browse for any `.exe`, and add inbound/outbound TCP or UDP port rules on the Port Rules page. Each change saves desired rules to `%LOCALAPPDATA%\Sift\firewall-rules.json` and asks `Sift.Admin.exe` (UAC) to apply them with `netsh advfirewall` (Windows Firewall / WFP). Rule names start with `Sift - `. The admin helper keeps an applied snapshot in `%PROGRAMDATA%\Sift\firewall-applied.json` and only adds, deletes or replaces changed rules.
- **In-app browser**: Home > Browser opens a real WebView2 page with address bar, back/forward/reload/home, external open, and request blocking using `browser_rules.json` (ad domains and ad path patterns) plus Domain Rules blocklist entries. Blocked requests get a 403 response inside the browser and are listed in the browser side panel. The WebView2 Runtime is required (already installed on most Windows 11 PCs). Logged-in state and history use a dedicated `%LOCALAPPDATA%\Sift\WebView2` profile.
- **HTTPS filtering**: Settings > HTTPS Filtering (BETA) starts a local HTTP/HTTPS proxy on 127.0.0.1, creates a local root CA in the CurrentUser trusted root store (Windows shows a certificate consent dialog), backs up Windows Internet Settings proxy values, points the proxy to Sift, and blocks matching URLs with a 403 page. It uses browser rules and Domain Rules blocklist entries only (not compiled filter-list tries). Disable restores the saved proxy; app exit also restores it. Apps that ignore the Windows proxy or pin certificates bypass or fail. Remove certificate deletes the Sift root from the current user store.
- **Tailscale**: Settings > Tailscale uses the installed `tailscale.exe` CLI (`status --json`, `up`, `down`, `logout`, `set --exit-node=<ip>`). It shows peers, online state and exit-node options. When Tailscale is not installed it says so and opens the official download page; it does not bundle Tailscale.
- **Proxy/VPN**: Settings > Proxy & VPN remains the VPN Gate catalog, scanner and L2TP tunnel page from Stage 7. The Windows proxy backup/set/restore is used by HTTPS filtering. Android per-app proxy profiles, root proxy mode, automation intents and trusted-network auto-pause have no Windows equivalent in this build and stay marked unavailable.
- **Installer and signing**: `installer/sift.iss` is an Inno Setup 6 script that installs the published app, `Sift.Admin.exe`, `Sift.Service.exe` and `sift-engine.exe`, and runs `Sift.Admin.exe service-uninstall` on uninstall to remove the service and restore DNS. `scripts/build-installer.ps1` publishes the app and builds the installer if ISCC.exe is installed. `scripts/sign.ps1` signs files with signtool.exe (if present) or PowerShell `Set-AuthenticodeSignature`, using a certificate from `-CertPath` or `SIFT_SIGN_CERT` and password from `-CertPassword` or `SIFT_CERT_PASSWORD`.

Limits that remain honest:
- The admin helper is only started by user actions that need UAC; no test in the automated suite approves UAC or changes system DNS, firewall rules or the system proxy.
- ISCC.exe, signtool.exe and Tailscale are not installed on the build machine used here, so the installer was not compiled or signed and Tailscale live commands were not run.
- HTTPS filtering does not use the compiled trie/bloom filter lists; only browser rules and Domain Rules. Certificate pinning sites will fail while filtering is on.

