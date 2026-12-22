# Sift for Windows

**Status: version 0.2.0. Stages 0 to 8 and the remainder feature batch are done. Branding: "Sift".**

The Windows 0.2.0 installer was compiled with Inno Setup 6 and signed, and it is published on GitHub release tag `win-0.2.0`. Windows releases use the `win-<version>` tag convention (for example `win-0.2.0`, then `win-0.3.0`). Pushing a `win-*` tag runs `.github/workflows/deploy-windows.yml`, which builds, signs and publishes the installer.

The Windows app has a local DNS engine and Windows service, compiled filter lists and GeoIP, live logs and statistics, domain rules with presets, firewall, WebView2 in-app browser, HTTPS filtering, Tailscale, VPN Gate catalog with persistent server database and tunnel connect, encrypted backup, CSV log export, trusted networks and update checks. See section "Source layout" and [`../../ImplementationPlan.md`](../../ImplementationPlan.md) for details and limits.

The plan was approved with defaults: WPF on .NET 10 (C#), Windows 11 x64 primary with Windows 10 22H2 x64 best-effort, brand Sift, English UI, no app-specific endpoint calls without approval.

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
# 1. Build the Go helper (needed by local filtering)
cd native/sift-engine; go build -o bin/sift-engine.exe .; cd ../..

# 2. Build and test the Windows app
dotnet build Sift.slnx
dotnet test tests/Sift.Core.Tests/Sift.Core.Tests.csproj
dotnet test tests/Sift.Ui.Tests/Sift.Ui.Tests.csproj   # FlaUI tests; opens the app window
dotnet run --project src/Sift.Desktop
```

The app finds the helper at `native/sift-engine/bin/sift-engine.exe`, next to `Sift.exe`,
or from the `SIFT_ENGINE_PATH` environment variable. Without the helper, Start filtering
shows an honest engine error.

To test blocking: add a Blocklist rule (for example `doubleclick.net`), click
**Start filtering** on Home, then run `nslookup -port=53053 doubleclick.net 127.0.0.1`.
Logs, Home widgets and Statistics show real session data. Logs are in memory only; use Export to save a CSV file.

## Free VPN servers (Proxy & VPN)

Open Settings > **Proxy & VPN**, or set the secondary tab to **Proxy**. Sift downloads the live
list of free public VPN Gate servers (University of Tsukuba), saves scan results in
`%LOCALAPPDATA%\Sift\vpn-servers.json`, and shows real attributes: country, host, score,
speed, sessions, uptime, users, traffic, protocols, logging policy, operator, and scan result.
**Scan all** runs parallel TCP 443 and ICMP probes across servers, and **Refresh** downloads the VPN Gate CSV endpoints in parallel with the protocol HTML page. The saved database keeps scan results across refreshes. Settings > VPN Servers controls automatic refresh: at app start Sift updates all VPN servers, then repeats at the selected 6, 12, 24 or 48 hour interval (or Manual). Failures show the real error in the VPN page, in a notification, and in the tray when notifications are on. Imported custom and public profiles stay in the database. Entries missing from the new VPN Gate list are marked "Not in latest VPN Gate list" without changing their last scan result or scan time. Servers marked offline by a scan and servers missing from the list are offered for purge after refresh or scan, with checkboxes to remove all or only selected servers after confirmation. A later scan of a missing server replaces that note with the new scan result.

**Progress and background work.** Sift shows a progress bar for downloads and processing tasks. A shared strip at the top of the shell shows background and long tasks from every page: filter auto-updates, VPN catalog refresh, GeoIP update, engine rule reloads, and manual downloads. Page sections show their own bars. Filter lists, VPN lists, GeoIP work, app scans, rule builds, DNS tests, public configs, and update checks run on worker threads. Parallel limits keep the app responsive and let other tasks continue.

**Resolve & connect all** tries the shown servers in order until one connects. It installs a missing OpenVPN or WireGuard client when needed. **Stop trying** cancels the sequence. During the sequence, the status card and the global strip show progress for the current server and installer.

**Connect** picks the first protocol the server offers that this PC can use:
- **MS-SSTP** or **L2TP/IPsec** through the built-in Windows VPN client (username `vpn`, password `vpn`; L2TP uses PSK `vpn`; full tunnel). SSTP uses the server `.opengw.net` host name. No extra client is needed.
- **OpenVPN** through `openvpn.exe` (or set `SIFT_OPENVPN_PATH`). Sift writes the server profile from the VPN Gate catalog, adds full-tunnel routing, and runs OpenVPN. If OpenVPN is missing, **Resolve & connect** downloads the official installer, checks its Windows Authenticode signature and publisher (`OpenVPN Inc.`), asks for Windows approval, installs it, then tries the server. Sift.Admin repeats the same check before it runs `msiexec`. The VPN status card keeps showing the download percent, signature check, installation step, or real setup error until the connection step starts.
- **WireGuard** through `wireguard.exe` (or set `SIFT_WIREGUARD_PATH`). When it is missing, **Resolve & connect** downloads the official installer, checks its Windows Authenticode signature and publisher (`WireGuard LLC`), then installs it in the same way. If verification fails, Sift shows the real Windows trust error or the actual publisher name in the VPN status card and snackbar and does not start the elevated installer.
- **SoftEther SSL-VPN** through the SoftEther VPN Client `vpncmd.exe` when installed (or set `SIFT_VPNCMD_PATH`). SoftEther has no silent installer, so Sift shows that reason when it is missing.
- If the required client is already installed and the server fails, Sift does not install or change anything; it shows the real client error message.

**Import profile** adds local WireGuard (`.conf`) and OpenVPN (`.ovpn`) files from disk. Sift validates the profile and saves it in `%LOCALAPPDATA%\Sift\vpn-servers.json` as a custom profile. Refresh, Scan all and purge keep custom profiles; they are stored only on this PC and are not sent to VPN Gate. WireGuard profiles need `[Interface]` with PrivateKey and Address, plus at least one `[Peer]` with PublicKey and Endpoint. OpenVPN profiles need a `remote` line. Use self-contained files with inline keys or certificates; external file paths next to the original `.ovpn` are not copied. WireGuard connects through `wireguard.exe /installtunnelservice` when WireGuard for Windows is installed (or set `SIFT_WIREGUARD_PATH`); Sift removes the tunnel service and temporary profile on disconnect or app exit. Custom OpenVPN profiles run through `openvpn.exe` without replacing the profile's own credentials. If the client is missing, the row says "Needs WireGuard" or "Needs OpenVPN".

After connect, Sift sends a fresh HTTPS request to check internet access and compares the
public exit IP with the direct IP. The status card shows Internet OK and the exit IP only when
the check succeeds. Disconnect and app exit remove temporary profiles, accounts and routes.

**Import public configs** downloads public OpenVPN `.ovpn` files from the third-party GitHub
list `9xN/auto-ovpn` and saves them in the same local VPN server database (`vpn-servers.json`).
The WireGuard public source was removed because it was one file from an unknown account with an
embedded private key. These entries are marked `IsPublicConfig`, keep their full config text, are
not marked missing by VPN Gate refresh, and connect through `openvpn.exe` like other profiles.
Sift does not control these files and does not guarantee that they work or are safe. The source is
listed in `src/Sift.Core/Vpn/PublicVpnConfigService.cs`.

**Disclaimer**: the Proxy & VPN page always shows a disclaimer: when you connect to a VPN server,
all data you send and receive (browsing activity, IP address, DNS queries and other traffic not
blocked by Sift) is shared with that VPN server and its operator. Free public VPN servers are
often run by unknown third parties and can read or log traffic. Use them only for non-sensitive
traffic, never for banking, passwords or private accounts.

Note: this PC needed the hidden `WAN Miniport (IP)` device re-scanned once to restore its
TCP/IPv4 binding before L2TP could assign an IP address (RAS error 720). If another PC shows
error 720, repair that miniport in Device Manager.

## Source layout

```text
Sift.slnx
├─ src/Sift.Core/            models, settings, rules, backup crypto, logs, VPN catalog, filter lists, updates, JSON stores
├─ src/Sift.Desktop/         WPF app: themes, views, view-models, browser/HTTPS/Tailscale/firewall/VPN services
├─ src/Sift.Service/         Windows service that runs the DNS engine on port 53 and restores DNS
├─ src/Sift.Admin/           UAC helper for service install, firewall rules and DNS restore
├─ tests/Sift.Core.Tests/    xUnit tests (148 passing; includes loopback DNS, VPN scanner, signature check, custom VPN profile, update feed, backup, auto-update and filter tests)
├─ tests/Sift.Ui.Tests/      FlaUI UI tests (launch the app window with a temp data folder)
└─ native/sift-engine/       Go DNS engine helper (loopback only, -control-stdin stop control)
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

The following Windows modules are implemented in the app (Stage 8; Core tests: 148 passing):

- **Filter lists and GeoIP**: Filter page downloads recommended or custom lists, compiles them with the Go helper (`sift-engine.exe -compile-input`), stores trie and bloom artifacts, and the engine loads enabled artifacts (`-trie`, `-bloom`). Settings > GeoIP Database downloads the sapics/ip-location-db IPv4 CSV and saves a compact binary database used by Statistics > Traffic Destinations. Recommended source: sapics/ip-location-db (PDDL 1.0).
- **System protection (`Sift.Service` + `Sift.Admin`)**: Settings > System protection installs the `SiftProtection` Windows service with UAC approval. The service runs `sift-engine.exe` on 127.0.0.1:53 (or the configured port), backs up active physical adapter IPv4 DNS, sets loopback DNS, and restarts the engine if it stops. Stop, disable or uninstall restores the saved DNS. On Windows shutdown the service keeps the DNS backup so the auto-start service reapplies loopback DNS after reboot. Built-in DoH apps can bypass system DNS.
- **Firewall**: Firewall tab lists installed apps from the registry and lets you add outbound per-app Block rules, browse for any `.exe`, and add inbound/outbound TCP or UDP port rules on the Port Rules page. Each change saves desired rules to `%LOCALAPPDATA%\Sift\firewall-rules.json` and asks `Sift.Admin.exe` (UAC) to apply them with `netsh advfirewall` (Windows Firewall / WFP). Rule names start with `Sift - `. The admin helper keeps an applied snapshot in `%PROGRAMDATA%\Sift\firewall-applied.json` and only adds, deletes or replaces changed rules.
- **In-app browser**: Home > Browser opens a real WebView2 page with address bar, back/forward/reload/home, external open, and request blocking using `browser_rules.json` (ad domains and ad path patterns), enabled compiled filter lists, plus Domain Rules blocklist entries. Blocked requests get a 403 response inside the browser and are listed in the browser side panel. The WebView2 Runtime is required (already installed on most Windows 11 PCs). Logged-in state and history use a dedicated `%LOCALAPPDATA%\Sift\WebView2` profile.
- **HTTPS filtering**: Settings > HTTPS Filtering (BETA) starts a local HTTP/HTTPS proxy on 127.0.0.1, creates a local root CA in the CurrentUser trusted root store (Windows shows a certificate consent dialog), backs up Windows Internet Settings proxy values, points the proxy to Sift, and blocks matching URLs with a 403 page. It uses browser rules, enabled compiled filter lists, and Domain Rules blocklist entries. Disable restores the saved proxy; app exit also restores it. Apps that ignore the Windows proxy or pin certificates bypass or fail. Remove certificate deletes the Sift root from the current user store.
- **Tailscale**: Settings > Tailscale uses the installed `tailscale.exe` CLI (`status --json`, `up`, `down`, `logout`, `set --exit-node=<ip>`). It shows peers, online state and exit-node options. When Tailscale is not installed it says so and opens the official download page; it does not bundle Tailscale.
- **Proxy/VPN**: Settings > Proxy & VPN is the VPN Gate catalog, persistent server database, scanner and tunnel page. It connects with MS-SSTP or L2TP/IPsec through the built-in Windows VPN client, OpenVPN when installed, WireGuard when installed, and SoftEther when installed. Import profile adds local WireGuard `.conf` and OpenVPN `.ovpn` profiles, and the model and client picker support WireGuard with an honest "Needs WireGuard" state when the client is missing. The Windows proxy backup/set/restore is used by HTTPS filtering. Android per-app proxy profiles, root proxy mode and automation intents have no Windows equivalent in this build and stay marked unavailable.
- **Filtering with a VPN server**: Sift filtering stays on automatically while a third-party VPN server is connected. On connect, Sift starts its local DNS tunnel, re-applies DNS to all active adapters (including the new VPN adapter), and keeps configured HTTPS filtering on. If the tunnel cannot start, Sift closes the VPN connection so traffic does not run unfiltered. Apps with built-in DoH/DoT, or apps that ignore the Windows proxy, can still bypass DNS or URL rules.
- **Installer and signing**: `installer/sift.iss` is an Inno Setup 6 script that installs the published app, `Sift.Admin.exe`, `Sift.Service.exe` and `sift-engine.exe`, and runs `Sift.Admin.exe service-uninstall` on uninstall to remove the service and restore DNS. `scripts/build-installer.ps1` publishes the app, builds `Sift.Admin` and `Sift.Service`, compiles the installer with Inno Setup 6, signs the installer and app `.exe`/`.dll` files, and writes the result to `publish\windows\x64\` (installer, `Sift-Windows-<version>.zip`, the app folder with dependencies and `windows-update.json`). Signing is required: set `SIFT_SIGN_CERT` and `SIFT_CERT_PASSWORD` for a trusted certificate, or use the local self-signed `signing\sift-codesign.pfx` (made by `scripts\new-codesign-cert.ps1`, not committed). `scripts/sign.ps1` signs with signtool.exe (if present) or PowerShell `Set-AuthenticodeSignature`. Push a `win-<version>` tag (for example `win-0.2.0`) to run `.github/workflows/deploy-windows.yml`, which builds and signs the installer and publishes it with the zip and the update feed on that tag's GitHub Release. A self-signed certificate is not trusted by Windows, so SmartScreen warns on first run.

## Windows remainder features

Home now shows Android-style quick actions: **Test ad blocking** (opens the real test page in the Sift browser), **DNS leak test** (runs the edge-dns probe and shows the result), **Domain Rules**, **Pause 15 min / Resume filtering**, **System protection**, **VPN servers**, **Browser**, **Statistics** and **Logs**. The power button starts and stops the local tunnel: **Start filtering** runs the filter engine on 127.0.0.1:53053, starts a relay on 127.0.0.1:53, and asks for administrator approval to point Windows DNS on all active adapters to 127.0.0.1. **Stop filtering**, pause, and app exit restore Windows DNS. A connected third-party VPN server automatically starts the same tunnel and covers the VPN adapter; if the tunnel cannot start, the VPN connection is closed. The tunnel filters system DNS; apps with built-in DoH can still bypass it unless blocked by firewall rules.

These Android features now have Windows equivalents:

- **Backup**: Settings > Data > Export saves settings, Domain Rules, firewall rules and filter list settings to JSON. You can add a passphrase to encrypt the file with AES-256-GCM and PBKDF2-HMAC-SHA256 in the Android backup format. Import restores the file and replaces the current settings and saved lists after confirmation; onboarding state and window placement stay local.
- **Logs**: Logs has search, a detail sheet with Block this domain and Whitelist domain actions, clear confirmation, and CSV export with the Android column layout. Settings > Data has Auto-delete old logs (keep all, 1, 3, 7 or 30 days), Clear logs, and Privacy > Export Local Logs. Logs are still in memory for the current session only.
- **Rule helpers**: Domain Rules has Quick Rule Presets that add real HOST and HOST-SUFFIX blocklist rules (Block DoH resolvers, Telemetry & Analytics, Social Trackers, OEM Telemetry, Crypto Miners), a searchable Rule Guide, and Reorder with Up/Down buttons. The guide says which rule types the Windows DNS engine enforces.
- **Statistics**: activity chart with 24 Hours, 7 Days, 4 Weeks and 12 Months ranges, today counters from local midnight, and a Top blocked domains card. Chart data comes from the current session only.
- **Filter lists**: Star or unstar a list and filter by Starred. Filter downloads and compilation run in parallel (4 at a time) with progress and per-list errors. Enable auto-update updates every enabled list at app start, then repeats at the selected 6, 12, 24 or 48 hour interval (or Manual). Disabled lists are skipped. Failed list names and real error messages appear on the Filter page, in a notification, and in the tray when notifications are on. Lists that return HTTP 403 or 404 are disabled automatically, and their downloaded files are removed. Update all shows progress and all failed lists with their errors.
- **Trusted networks**: Settings > Trusted networks reads the current Wi-Fi name with `netsh wlan show interfaces`, saves trusted networks, and pauses local filtering while connected to one. It starts filtering again when the PC leaves the network and Auto-reconnect is on. The Windows service is not paused.
- **App Management**: Settings > App Management lists installed apps. Windows gives no per-app DNS query counts without an administrator ETW or WFP session, so the page states that usage reports are not available.
- **Updates**: Settings > Update channel saves Stable, Beta or Nightly. Check for updates reads the Windows installer feed at `windows-update.json` (raw file on `main`; override with `SIFT_UPDATE_FEED_URL`), checks the selected channel, and reports an update when the feed version is newer than this build. `scripts/build-installer.ps1` writes the channel entry with the installer URL and SHA-256 hash. If the feed is unavailable or has no entry for the channel, Sift falls back to the public GitHub releases API for `yashiscool123/Sift` and requires a Windows `.exe` or `.msi` asset with a newer version. The result is an honest message when no installer exists.

Still Android-only or not implemented: Root Proxy Mode, Automation Intent Control, SNI proxy rules, and per-app targeting in Domain Rules. Tor and Shadowsocks proxy profiles, Android's native VPN service and APK updater, widgets, Quick Settings tile, and Tasker integration have no Windows equivalent. WireGuard and OpenVPN custom profile files are supported on Windows through their installed clients; ProtonVPN-style profiles work only when they are self-contained WireGuard `.conf` or OpenVPN `.ovpn` files.

Limits that remain honest:
- The admin helper is only started by user actions that need UAC; no test in the automated suite approves UAC or changes system DNS, firewall rules or the system proxy.
- The Windows 0.2.0 installer was compiled with Inno Setup 6 and is signed. signtool.exe, wireguard.exe and openvpn.exe are not installed on the build PC, so signing used PowerShell `Set-AuthenticodeSignature` with the local self-signed certificate. Windows SmartScreen still warns until a trusted code-signing certificate is set with `SIFT_SIGN_CERT` and `SIFT_CERT_PASSWORD`. Live WireGuard/OpenVPN connections were not run.
- HTTPS filtering enforces enabled compiled filter lists alongside browser rules and Domain Rules; certificate pinning sites will fail while filtering is on.

