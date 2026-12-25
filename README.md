<div align="center">      
  <img src="fastlane/metadata/android/en-US/images/icon.png" width="128" height="128">
  <h1>Sift</h1>
  <p><strong>Sift</strong> is a free, open-source ad blocker for Android, Android TV, and Windows.</p>
<p>It blocks ads, trackers, and malware system-wide using local VPN-based DNS filtering — no root required, no data collection.</p>
<p>Built with Jetpack Compose and Material 3 on Android and Android TV, and WPF on Windows, with a milky glass look and glossy labels.</p>
<p>Current release: <strong>v9.1.4</strong> (<code>app.ys.sift</code>). Sift for Windows is <strong>v0.5.4</strong>.</p>
<p>Website and update feeds: <a href="https://sift-updates.vercel.app">sift-updates.vercel.app</a></p>
<p><em>A fork of <a href="https://github.com/pass-with-high-score/blockads-android">pass-with-high-score/blockads-android</a>, baselined at v7.2.2 and further developed by <a href="https://github.com/yashiscool123">yashiscool123</a>.</em></p>
  <br><br>
  <a href="https://github.com/yashiscool123/Sift/releases">
    <img src="https://img.shields.io/github/v/release/yashiscool123/Sift">
  </a>
  <a href="https://github.com/yashiscool123/Sift/releases">
    <img src="https://img.shields.io/github/downloads/yashiscool123/Sift/total">
  </a>
  <br><br>
  <h4>Download</h4>
  <a href="https://f-droid.org/packages/app.pwhs.blockads">
    <img src="https://fdroid.gitlab.io/artwork/badge/get-it-on.png" height="80" alt="Get it on F-Droid">
  </a>
  <a href="https://github.com/yashiscool123/Sift/releases">
    <img src="https://raw.githubusercontent.com/NeoApplications/Neo-Backup/034b226cea5c1b30eb4f6a6f313e4dadcbb0ece4/badge_github.png" height="80">
  </a>
  <br><br>
    <a href="https://apt.izzysoft.de/packages/app.pwhs.blockads">
    <img src="https://gitlab.com/IzzyOnDroid/repo/-/raw/master/assets/IzzyOnDroidButtonGreyBorder_nofont.png" height="54" alt="Get it at IzzyOnDroid">
  </a>
</div> 

---  

## Applications

* **Sift for Android** (`app/`) — phone and tablet app with local VPN filtering, root proxy mode, HTTPS filtering, firewall, per-app rules, ML domain classifier, DNS provider catalog, VPN server catalog, widgets and Quick Settings tile.
* **Sift TV** (`blockadstv/`) — Android TV app with D-pad navigation, glass cards, DNS setup, filter updates, proxy profiles, port firewall and query logs.
* **Sift for Windows** (`src/`, `Sift.slnx`) — WPF app (v0.5.4) with local DNS engine and Windows service, compiled filter lists, GeoIP, live logs and statistics, rules and presets, firewall, in-app browser, HTTPS filtering, Tailscale, VPN Gate catalog and tunnel tools, encrypted backup, trusted networks and update checks. See [`documentation/windows/README.md`](documentation/windows/README.md).
* **Sift website** (`website/`) — Vercel homepage and public update feeds used by the Android, Android TV and Windows apps. See [`website/README.md`](website/README.md).

## Screenshots

Latest Android phone and Android TV screenshots of the milky glass UI (December 2026):

<div align="center">
  <img src="documentation/screenshots/glass_phone_home.png" width="200" alt="Sift phone Home screen with milky glass cards">
  <img src="documentation/screenshots/glass_phone_home_protected.png" width="200" alt="Sift phone Home screen while connecting with milky glass cards">
  <br><br>
  <img src="documentation/screenshots/glass_tv_home.png" width="640" alt="Sift TV Home screen with milky glass cards">
</div>

Older phone captures, including onboarding, DNS, firewall, rule presets, appearance and ML classifier flows, are kept in [`documentation/screenshots/`](documentation/screenshots/). Store screenshots live in [`fastlane/metadata/android/en-US/images/`](fastlane/metadata/android/en-US/images/).

---

## Features

* Dual Routing Modes: System-wide ad blocking via VPN (no root needed) OR Root Proxy Mode (via iptables)
* Privacy-first Optional Crash Reporting & Manual Local Logs Export
* Comprehensive Onboarding Flow (Permissions, Battery Optimization, Opt-in telemetry)
* WireGuard Profile Import
* HTTPS Filtering with userspace TCP/IP stack — per-app MITM, cosmetic CSS, JS scriptlets
* CA cert install verification (auto-refresh after returning from Settings)
* 284-domain curated passthrough list keeps banking, payments and gov apps working
* 135+ built-in filter lists curated (StevenBlack, AdGuard DNS, EasyList, OISD, HaGeZi, 1Hosts, GoodbyeAds, and regional/security feeds)
* Region-aware defaults — auto-enables filters for your language
* Real-time DNS query logs with search & filtering
* Security protection — blocks phishing, malware, and malvertising domains
* Dark / Light / OLED / System theme with Material 3 dynamic colors and a milky glass look with glossy labels
* 7 accent color options + Material You dynamic theming
* Sift TV app for Android TV with remote-friendly navigation
* Sift for Windows (WPF) with local DNS engine and Windows service, compiled filter lists, firewall, in-app browser, HTTPS filtering, Tailscale, VPN Gate catalog with persistent server database, public OpenVPN/WireGuard config import from GitHub lists, WireGuard/OpenVPN profile import, Windows installer update feed, encrypted backup, CSV log export and trusted networks
* VPN server catalog with a permanent disclaimer: connected traffic is shared with the VPN server and its operator; public `.ovpn` / `.conf` configs can be imported from third-party GitHub lists on the VPN screen
* On-device ML domain classifier for ads, telemetry, trackers, phishing and DGA domains
* VPN server catalog with OpenVPN, WireGuard, SOCKS5 and MASQUE profiles
* Quick Settings tile & home screen widget
* Custom block/allow rules and whitelisting
* Per-app filtering (bypass VPN for selected apps)
* Encrypted DNS (DoH, DoH/3, DoT, DoQ, ODoH, and DNS Stamps) with 47 built-in providers (AdGuard, Cloudflare, Quad9, Mullvad, Control D, CleanBrowsing, NextDNS, DNS.SB, UncensoredDNS, Digitale Gesellschaft, Njalla, LibreDNS, FFMUC, Applied Privacy, Quad101, dnsforge.de, and more), live latency benchmarking, and one-tap **Fastest DNS** selection
* Dedicated **Uncensored** DNS category for zero-filter, censorship-resistant resolvers
* **Tor Network Connect** via SOCKS5 (`127.0.0.1:9050` / Orbot / InviZible Pro) with automatic Tor daemon VPN-bypass prevention
* HTTP/3 (QUIC) and direct DoH/DoH3 blocked by default: UDP 443 and known DoH endpoints are closed for every app, with or without HTTPS filtering, so nothing resolves or fetches around the filter; apps that need HTTP/3 can be exempted one by one (Settings → HTTPS Filtering → Exception apps)
* Fail-closed tunnel: no traffic leaves the device before the filter is up, IPv6 stays inside the tunnel whenever the network can carry it, and the Android Auto style app bypass is an explicit opt-in toggle instead of the default
* Auto-update filter lists on schedule (6h / 12h / 24h / 48h)
* Export / Import settings backup
* Auto-reconnect on boot
* Multi-language support (English, Vietnamese, Japanese, Korean, Chinese, Thai, Spanish)
* 100% local — all data stays on your device

---

## Roadmap & Planned Enhancements

The following roadmap reflects end-user feedback, security hardening priorities, and developer-driven architectural improvements:

### Phase 1 — Security Hardening & Reliability (v7.3.0 – v7.4.0)
* [x] **Automation Intent Security (v7.3.0)**: Gate `TaskerReceiver` broadcasts behind a user opt-in toggle and constant-time bearer token verification so third-party apps cannot silently disable protection or switch proxy profiles.
* [x] **In-App Browser Hardening (v7.3.0)**: Restrict `WebView.setWebContentsDebuggingEnabled` to debug builds only, validate intent URL schemes (`http://`/`https://` only) in `BrowserActivity`, disable `allowFileAccess`/`allowContentAccess`, and gate `ElementPickerBridge` callbacks on active picker state.
* [x] **Backup & Secret Hygiene (v7.3.0)**: Configure `backup_rules.xml` and `data_extraction_rules.xml` to exclude sensitive WireGuard keys, proxy credentials, Tailscale state, and the local MITM CA private key (`ca.key`) from unencrypted cloud backups; add optional AES-256-GCM encrypted backup export/import.
* [x] **Updater, ZIP & Filter Hardening (v7.3.0)**: Verify APK SHA-256 & signing certificate match in `GitHubUpdateController`, enforce ZIP download/extracted caps in `FilterDownloadManager`, block `!#include` HTTPS downgrades, and harden Go MITM local server headers/UID gating.
* [x] **Root Proxy Engine Watchdog (v7.4.0)**: Add active Go engine liveness probing in `RootProxyService` (phone & TV) so `iptables` rules are torn down immediately if the engine exits unexpectedly, preventing silent DNS blackouts.
* [x] **Atomic Filter Updates, Safe JSON Parsing & Async Startup (v7.4.0)**: Stage local recompiles and ZIP extractions atomically, replace brittle regex/split JSON fallbacks with `kotlinx.serialization`, remove main-thread `runBlocking` from widget/shortcut intents, and unwrap `TRANSPORT_VPN` to physical networks on API 22+.
* [x] **API 22+ & ARMv7 Compatibility**: Maintain full Android 5.1+ (API 22+) and 32-bit `armeabi-v7a` support across services, workers, and network monitors.

### Phase 2 — End-User Core Experience & Controls (v7.4.x)
* [x] **Interactive Query Log Actions & Attribution**: Tap any DNS query log entry to see exactly which filter list(s) blocked it, and one-tap **Allow / Block globally or per-app** directly from the log sheet.
  * Done: domain detail sheet shows all matching filter lists and global/per-app allow/block actions.
* [x] **Per-App Domain Rules & App Exclusion**: Allow/block specific domains per application without disabling protection globally, plus quick per-app adblock bypass (`addDisallowedApplication` / UID exclusion).
  * Done: per-app domain rules are enforced in the engine, and whitelisted apps are passed to `addDisallowedApplication` or excluded from root-mode DNS redirection.
* [x] **Pause Timer Choices & Quick Re-Enable**: Extend the notification/tile pause options beyond 1 hour (15m / 30m / 1h / 4h / until Wi-Fi change) with a live countdown.
  * Done: pause picker on Home quick actions, timed resume worker, Wi-Fi-change receiver, countdown notification, and Resume action.
* [x] **Whitelist Filter List Subscriptions**: Native support for subscribing to `allowlist` / `@@||` exception lists alongside blocklists so false positives can be managed automatically.
  * Done: allowlist lists are detected on add/seed, parsed into exception domains, and applied as local DIRECT rules and Kotlin-side allow checks.
* [x] **Filter Health & Rule Tester**: Filter health summary (enabled, rules, outdated) and a domain rule tester that shows block/allow status and matching filter lists.

### Phase 3 — Profiles, Automation & Network Intelligence (v7.5.x)
* [x] **Context-Aware Auto-Profiles**: Automatically switch DNS provider, WireGuard/proxy profile, and filter aggressiveness based on Trusted Wi-Fi SSID, cellular network, or roaming state.
  * Done: opt-in rules in Trusted Networks switch routing mode, filter level, active WireGuard profile and built-in DNS provider; the network monitor applies them on connectivity changes.
* [x] **Firewall Default-Deny & LAN Isolation**: Optional "Block internet for newly installed apps" prompt, roaming-only block toggle, and per-app LAN (`RFC1918`) access restriction.
  * Done: default-deny blocks undecided apps, per-app roaming-only and LAN toggles are stored in Room (v24). LAN isolation is enforced in Root/Shizuku mode via iptables owner rules and in VPN mode by the Go engine (`LanBlockChecker` drops RFC1918, ULA, link-local and loopback flows from blocked apps in full-tunnel TCP/UDP and packet-routed paths). When any LAN rule is active, the VPN keeps LAN routes inside the tunnel instead of excluding them so blocked apps cannot bypass the check. Requires a rebuilt `tunnel.aar`.
* [x] **Bandwidth & Battery Insights**: Minimal notification mode (hide live counters to reduce wakeups), per-app blocked request trends, and estimated data/battery saved.
  * Done: Minimal notification toggle hides live counters, Statistics shows per-app trends plus estimated data/battery saved for today.
* [x] **Shizuku / ADB Mode & Multi-Tunnel WireGuard**: Support non-root ADB/Shizuku setup where applicable and multiple concurrent or app-scoped WireGuard split-tunnels.
  * Done: root mode falls back to a Shizuku shell when root is unavailable, where Shizuku can run `iptables`. WireGuard mode can be scoped to selected apps with `addAllowedApplication`, and VPN Settings now lets you select multiple WireGuard profiles to run concurrently: the Go engine runs one adapter per profile, routes packets by longest-prefix AllowedIPs match, and source-NATs each tunnel to its own interface address with reverse NAT on return. Requires a rebuilt `tunnel.aar`.

### Phase 4 — Optional Identity & Fingerprint Hardening (proposed)

Blocking an ad removes one request, but the resolver still sees who asked what, and a page can still recognise the device. Everything below is **opt-in** and off by default; unchecked items are not implemented or only partly implemented, so the list doubles as the reviewable direction of travel.

* [x] **Per-query identity masking**: randomize the DNS transaction ID and source port per upstream query, apply 0x20 case randomization to the query name, and pad with EDNS0 to a fixed block size, so a resolver cannot correlate repeated lookups by packet shape, ID sequence or timing.
  * Done in the Go resolver: random transaction IDs, 0x20 qname randomization, EDNS0 padding to 128-byte blocks, original ID/question restored for the client. Source port remains OS-assigned ephemeral. Requires a rebuilt `tunnel.aar` to ship.
* [x] **EDNS Client Subnet scrubbing**: strip ECS options from forwarded queries so an upstream resolver (and whoever it forwards to) cannot derive the device's subnet or coarse location.
  * Done in the Go resolver; requires a rebuilt `tunnel.aar`.
* [x] **Rotating encrypted transports**: reuse one long-lived DoH/ODoH session but rotate the relay and resolver on a schedule, so no single upstream accumulates a browsing pattern; expose it as a "Resolve via relay" switch next to the existing ODoH option.
  * Done: "Resolve via relay" switch rotates the configured ODoH relay with a public relay on reconnect; the Go resolver also accepts comma-separated relays and rotates per query.
* [x] **CNAME uncloaking**: walk the answer chain and block first-party subdomains that CNAME to known tracker hosts — name matching alone cannot see these.
  * Done in the Go DNS path: CNAME targets are checked against enabled ad-block tries and blocked with reason `cname_uncloak`.
* [x] **Local DNS response cache**: serve repeated lookups from memory with a short TTL to cut latency, battery use and the number of queries leaving the device.
  * Done in the Go resolver: 512-entry in-memory cache honoring answer TTL (15s–1h clamp), bypassed for errors.
* [x] **Fail-closed by default**: the tunnel is built with `setBlocking(true)`, so nothing leaks while the engine starts or after it dies; IPv6 is routed whenever the device has IPv6 connectivity, and `allowBypass()` — the wireless Android Auto escape hatch — is reachable only through the "Allow Apps to Bypass VPN" toggle.
* [x] **Block QUIC and DoH3 by default**: HTTP/3 filtering is on out of the box and now applies to every app, not just browsers under HTTPS filtering; DoH bypass blocking is on by default too, and both share a per-app exception list (`filter_exempt_apps`, edited at Settings → HTTPS Filtering → Exception apps) resolved to UIDs and handed to the engine.
* [x] **Browser header fingerprint masking**: randomize User-Agent, Client Hints and `Accept-Language` per site in the in-app browser, trim Referer, and strip `utm_*` / `fbclid` parameters before the request leaves the device.
  * Done: per-site UA/Accept-Language/`sec-ch-ua*` headers and tracking-parameter stripping in Android and Windows browsers, with Referer removal on Windows.
* [x] **Hostname and local-discovery leaks**: randomize the device hostname announced over mDNS/LLMNR and the DHCP client identifier, so the model and the owner's chosen name are not broadcast on every Wi-Fi network joined.
  * Done: opt-in "Block local discovery (mDNS/LLMNR)" drops UDP 5353 (mDNS), 5355 (LLMNR), 137 (NetBIOS) and 1900 (SSDP) in VPN mode and adds iptables DROP rules in Root/Shizuku mode. Opt-in "Randomize device hostname" uses root or Shizuku to set a random `net.hostname` and system `device_name` (which modern Android uses for DHCP hostname option 12 and device naming) while connected, and restores the saved values on disconnect. Android's DHCP client identifier (option 61) is generated by netd from the interface MAC and cannot be changed by an app, even with root; it follows the system's per-network Wi-Fi MAC randomization unless a custom DHCP client or netd is used.
* [x] **Canvas / WebGL / audio noise** for the in-app browser, applied per session and per site, so scripted fingerprinting cannot build a stable device ID across visits.
  * Done: per-host seeded canvas, WebGL and audio noise script in Android and Windows browsers.
* [x] **Traffic shaping for HTTPS Filtering**: pad MITM'd TLS records and add jitter so record sizes and burst timing do not fingerprint the page being loaded.
  * Done in the Go MITM relay: both directions split writes into 512–1200 byte chunks with random microsecond jitter, and TLS 1.3 records are padded with RFC 8446 zero padding to 512-byte buckets using a keylog-derived record shaper (the Go `crypto/tls` package exposes no padding API). TLS 1.2 connections still get chunk/jitter shaping. Requires a rebuilt `tunnel.aar`.
* [x] **Retention-first defaults**: one policy (`DnsLogRetention`) decides when DNS logs are pruned, and the periodic cleanup worker, the daily maintenance pass and both log screens all use its cutoff — the previous 14-day fallback in the daily pass is gone; the default window is 7 days instead of "keep everything", and an explicit "never" choice is now honoured by every prune path.

---  

## Community

Join our community:  
[![Reddit](https://img.shields.io/badge/Reddit-Join%20Community-orange?logo=reddit)](https://www.reddit.com/r/Sift/)
[![Telegram Channel](https://img.shields.io/badge/Telegram-Channel-blue?logo=telegram)](https://t.me/blockads_android)
[![Telegram](https://img.shields.io/badge/Telegram-Join%20Chat-blue?logo=telegram)](https://t.me/blockads_android_chat)

## Sponsor

If you enjoy Sift, consider supporting the project! Your sponsorship helps us maintain and
improve the app.

[![Sponsor](https://img.shields.io/badge/Sponsor-❤️-red?logo=github-sponsors)](https://github.com/sponsors/yashiscool123)

## Build Instructions

### Requirements

* [Android Studio](https://developer.android.com/studio) Ladybug or newer
* JDK 17 or higher
* Android SDK 36 (min SDK 22, including 32-bit `armeabi-v7a`)
* *(Optional - only needed if modifying Go tunnel)* [Go](https://go.dev/doc/install) 1.23+ and [gomobile](https://pkg.go.dev/golang.org/x/mobile/cmd/gomobile)

### Steps

> [!TIP]
> Historical versions of the Go binary (`tunnel.aar`) were committed in the past before being moved to GitHub Releases. To avoid downloading ~1.2GB of old binaries, **use blobless clone (`--filter=blob:limit=1m`)** to download only ~20MB.

1. Clone the repository:
   ```bash
   git clone --filter=blob:limit=1m https://github.com/yashiscool123/Sift.git
   cd Sift
   ```
   *(Or for a shallow clone: `git clone --depth=1 https://github.com/yashiscool123/Sift.git`)*

2. **(Optional)** Build the Go tunnel AAR/JAR from source (with Android 15 16KB page size support):
   ```bash
   ./scripts/build_tunnel.sh
   # Or
   ./gradlew -Ptunnel.source=local buildGoTunnel
   ```
   *Note: This is completely optional. Gradle automatically resolves a prebuilt, checksum-pinned `tunnel.aar` from GitHub Releases by default. You do not need Go or NDK unless you are modifying Go code in `tunnel/`. See [docs/TUNNEL.md](docs/TUNNEL.md).*

3. Open the project in Android Studio

4. Sync Gradle and run the app on a device or emulator

5. Build from command line:
   ```bash
   ./gradlew :app:assembleGithubDebug :blockadstv:assembleGithubDebug
   ./gradlew :app:lintGithubDebug :blockadstv:lintGithubDebug
   ./gradlew :app:assembleGithubRelease :blockadstv:assembleGithubRelease   # needs signing key
   ```
   Release builds must be signed. Put `key.properties` and the keystore it names (default `release.jks`) in the project root; release tasks stop when they are missing. Both files stay local and are not committed.

6. Build and test the Windows app (optional, .NET 10):
   ```bash
   dotnet build Sift.slnx
   dotnet test tests/Sift.Core.Tests/Sift.Core.Tests.csproj
   dotnet run --project src/Sift.Desktop
   ```
   The script `scripts/build-installer.ps1` publishes the app, builds `Sift.Admin`/`Sift.Service`, compiles the Inno Setup 6 installer, signs the installer and app files, and writes the result to `publish/windows/x64/`:
   ```powershell
   ./scripts/build-installer.ps1 -Version 0.4.0 -Channel stable -Tag win-0.4.0
   ```
   Inno Setup 6 is required (ISCC.exe on PATH, in Program Files or in `%LOCALAPPDATA%\Programs\Inno Setup 6`). Signing is required: set `SIFT_SIGN_CERT` and `SIFT_CERT_PASSWORD` for a trusted certificate, or let the script use the local self-signed `signing\sift-codesign.pfx`. A self-signed certificate is not trusted by Windows, so SmartScreen warns on first run.

   To publish a Windows release, push a `win-*` tag (for example `win-0.4.0`). The workflow `.github/workflows/deploy-windows.yml` builds and signs the installer, uploads it with the zip to the GitHub Release, and commits the new `windows-update.json` to `main`. Set `SIFT_SIGN_CERT_BASE64` and `SIFT_CERT_PASSWORD` secrets for a trusted certificate.

### Published builds

Release binaries live under `publish/`, split by OS and platform: `publish/android/phone`, `publish/android/tv`, `publish/android/tunnel` and `publish/windows/x64`. Old and new versions sit side by side:

- **Android APKs** keep the version in the file name, for example `Sift_9.0.0_github-arm64-v8a-A8-release.apk`, `Sift_9.0.0_github-universal-all-release.apk` and `SiftTV_9.0.0_github-arm64-v8a-A8-release.apk`. Store-flavor APK names also carry the version, for example `Sift_9.0.0_store-universal-all-release.apk` and `SiftTV_9.0.0_store-universal-all-release.apk`. Older builds such as `Sift_8.9.0_...` and `SiftTV_8.9.0_...` stay in the same folder.
- **Store bundles**: the current Play bundles are `app-store-release.aab` (phone) and `blockadstv-store-release.aab` (TV). Older bundles carry their version in the name, for example `app-8.9.0-store-release.aab` and `blockadstv-8.9.0-store-release.aab`.
- **Legacy universal APKs**: `app-universal-release.apk` and `blockadstv-universal-release.apk` copy the current universal `github` APK for old installs that look for those names.
- **Windows**: `publish/windows/x64/` keeps each version side by side, for example `SiftSetup-0.4.0.exe`, `Sift-Windows-0.4.0.zip` and the unpacked `Sift-Windows-0.4.0/` folder next to the older `0.3.0` files. `windows-update.json` holds the feed entry for the current stable version.

Git tracks only `publish/README.md`. There are two sync paths, one for Android and one for Windows:

- **Android** — copy signed Android release files from the local Gradle outputs into `publish/android/`:
   ```bash
   ./gradlew :app:assembleGithubRelease :blockadstv:assembleGithubRelease
   ./gradlew --no-build-cache :app:bundleStoreRelease :blockadstv:bundleStoreRelease
   ./scripts/publish-android.sh
   ```
   The script needs `key.properties` and `release.jks`, copies the current APKs, store bundles and `tunnel.aar`, and stops when any APK is not signed.
- **Windows** — sync `publish/windows/x64/` from the GitHub `win-*` release assets:
   ```bash
   ./scripts/sync-windows-publish.sh                         # newest win-* release
   ./scripts/sync-windows-publish.sh win-0.3.0 win-0.4.0   # older and newer side by side
   ```
   For each tag the script downloads `SiftSetup-<version>.exe`, `Sift-Windows-<version>.zip` and `windows-update.json`, checks the installer SHA-256 against the release feed, and unpacks the `Sift-Windows-<version>/` folder. `windows-update.json` is updated only from the newest `win-*` release. Older version files stay in the folder. Set `GITHUB_TOKEN` for a higher GitHub API rate limit.

---  

## How It Works

Sift routes DNS queries locally either through a VpnService (Vpn Mode) or via iptables redirection (Root Proxy Mode). These queries are matched against loaded filter lists using a memory-efficient Trie data structure. Matching queries are blocked locally, while all other traffic passes through normally — no data leaves your device.

When HTTPS Filtering is enabled, a userspace TCP/IP stack (gVisor netstack via tun2socks) terminates each TCP/UDP flow in Go, looks up the owning app UID via Android's `ConnectivityManager.getConnectionOwnerUid()`, and only MITMs flows from selected browsers. Cert-pinned apps and the 284-domain curated passthrough list bypass MITM cleanly. Cosmetic CSS rules and EasyList `##+js(…)` / AdGuard `#%#//scriptlet(…)` scriptlets are injected into HTML responses via a tiny in-memory local asset host.

### VPN Connection, DNS & Post-Connect Internet Reliability

To keep browsing accessible after VPN connect (including beyond the 30-second idle/cache window) while keeping all filter and firewall rules effective across the Go tunnel, Android VPN service, and Windows VPN/local-tunnel stack:

1. **Go DNS Resolver Idle Reconnects, `0.0.0.0` Guard & Internal WireGuard DNS (`tunnel/internal/dns/`, `tunnel/internal/wireguard/`)**
   * `resolver.go`: `NewResolver` sets `IdleConnTimeout: 30 * time.Second` on the DoH/ODoH HTTP/2 `http.Transport` and `MaxIdleTimeout: 30 * time.Second` on the DoH3 `http3.Transport` `quic.Config`; `Configure()` and `queryPlain()` reject unspecified/wildcard addresses (`0.0.0.0`, `::`) so invalid upstreams are never dialed.
   * `transport.go`: `getOrCreateQUICConn` sets `MaxIdleTimeout: 30 * time.Second` on the DoQ `quic.Config`, and DoH/DoQ/DoH3 bootstrap falls back to A-record resolution when system lookup fails inside Android VPN mode.
   * **Hardening**: `queryDoH` closes idle connections and retries on any transient/stale connection error (not only `"EOF"`), `queryDoH3` closes idle HTTP/3 connections on retry, `h3Transport.Dial` closes each `quic.Transport` and `net.UDPConn` when its `quic.Conn` closes, `getOrCreateQUICConn` / `resetQUICConn()` verify `quicConn.Context().Err()` and close `quicTransport` + `quicUDPConn` so 30s idle cycles never leak UDP sockets, and private/CGNAT WireGuard DNS servers (`SetWgDnsForwarder`) query directly inside `WgOutbound` via `UdpDnsForwarder` instead of timing out via `protectFn`.

2. **Full-Tunnel TUN, OpenVPN/Proxy Internet Access & Ruleset Enforcement (`tunnel/fulltunnel.go`, `tunnel/engine_dns_server.go`, `tunnel/internal/openvpn/`, `tunnel/proxy_delay.go`)**
   * **Fail-closed TUN & MTU alignment (`VpnTunnelBuilder.kt`, `engine_mitm.go`)**: Android configures `setBlocking(true)` and TUN MTU `1350` (direct) or `1280` (WireGuard); `defaultTunMTU` in `engine_mitm.go` is aligned to `1350` so gVisor does not emit oversized packets into the TUN.
   * **IPv4-only OpenVPN / VPN Gate protection (`engine_dns_server.go`, `engine_dns_query.go`, `fulltunnel.go`, `openvpn/client.go`)**: Both `serveDNS` (full-tunnel DNS) and `handleDNSQuery` suppress `AAAA` answers and `newFullTunnelUdpHandler` drops non-DNS IPv6 UDP flows when an IPv4-only proxy (`openvpn`) is active so dual-stack browsers do not hit IPv6 `ERR_CONNECTION_RESET`. `openvpn.Client` automatically resets its session if the transport pump exits unexpectedly so new dials reconnect cleanly, and `testProxyNodeDelayWithProtect` supports `openvpn` alongside proxy protocols.
   * **Live-tunnel internet probe (`proxy_delay.go`, `wireguard_delay.go`)**: When `Engine` already has an active proxy/OpenVPN client or running `WgOutbound`, `TestProxyDelay` and `TestWireGuardDelay` probe through the live tunnel session rather than spawning a duplicate conflicting client.
   * **Resilient TUN write drain (`fulltunnel.go`)**: `bufferedTun.drain()` retries `EAGAIN`/`EWOULDBLOCK`/`EINTR` and drops only single packets on transient write errors instead of exiting permanently, stopping only when `halt()` is called or the TUN file descriptor itself is closed.
   * **Uniform L3/L4 filter & port rules (`fulltunnel.go`, `PortRuleCompiler.kt`)**: `StartFull` evaluates `evaluateFlowRuleset` and `blockWebRTC` before handing TCP flows to either `newMitmTcpHandler` or `newFullPassthroughTcpHandler`, so port/ruleset blocks remain active when HTTPS filtering is enabled; `PASS` / `PASS-RULE` port-firewall allows proceed through the adblock/proxy/HTTP3 pipeline instead of bypassing proxy or QUIC checks.
   * **DoT / DoH / HTTP3 gates**: TCP `853` (DoT) is closed fast, UDP `443` (QUIC/HTTP3 via `filterHttp3`) and known DoH IPs (`blockDohBypass`) are blocked unless an app UID is in `filterExemptUIDs`. Note: if Android System **Private DNS** is set to Strict (`MODE_HOSTNAME` in `PrivateDnsMonitor.kt`), Android refuses port `53` fallback.

3. **Android System Default DNS Resolution, Startup Probe & UI Polish (`SystemDnsResolver.kt`, `VpnSessionController.kt`, `TvVpnService.kt`)**
   * **Real System Default DNS (`SystemDnsResolver.kt`, `DnsProviderViewModel.kt`, `VpnEngineCoordinator.kt`, `TvVpnService.kt`)**: Instead of showing or connecting to `0.0.0.0`, Sift resolves the active non-VPN physical network's real DNS servers (preferring Wi-Fi > Ethernet > Cellular and global IPv4 over link-local IPv6), displays them live in Home and DNS Server screens, uses the resolved IP for latency checks, and updates dynamically on network changes.
   * **Verify-failure backoff (`VpnSessionController.kt`, `AdBlockVpnService.kt`)**: Repeated `verifyInternet` failures (`VERIFY_TIMEOUT_MS = 15s`) notify once and back off (`1s, 2s, 5s, 10s, 20s, 30s`) instead of thrashing the TUN every second.
   * **Physical IPv6 detection & WireGuard route hygiene (`NetworkInfoHelper.kt`, `VpnTunnelBuilder.kt`)**: `hasRoutableIpv6` unwraps `TRANSPORT_VPN` to inspect the physical network rather than `fd00::2`, and WireGuard `excludeLan` below API 33 preserves decomposed LAN-bypass routes without overwriting them with `0.0.0.0/0`.

4. **Windows System DNS, VPN + Filtering & UI Virtualization (`src/Sift.Desktop/`, `src/Sift.Core/`, `src/Sift.Admin/`)**
   * **Real System Default DNS (`SystemDnsResolver.cs`, `EngineOptions.cs`, `DnsLeakService.cs`, `DnsServerViewModel.cs`)**: Resolves real upstream DNS servers from active Windows adapters (with `DnsManager` backup fallback while loopback DNS is active) instead of `0.0.0.0`, and skips `--no-v6` adapter DNS override when `[::1]:53` is unavailable.
   * **Dual-stack loopback relay (`DnsRelay.cs`, `LocalTunnelManager.cs`)**: `LocalTunnelManager` runs `DnsRelay` on `127.0.0.1:53` and (when IPv6 is available) `[::1]:53`, forwarding both to `sift-engine.exe` on `127.0.0.1:53053`.
   * **IPv4 + IPv6 DNS backup, VPN probe & drift enforcement (`DnsManager.cs`, `Sift.Admin/Program.cs`, `VpnViewModel.ConnectAll.cs`)**: `DnsManager` backs up and restores both IPv4 and IPv6 DNS servers, applies loopback DNS to all active adapters (including VPN adapters via `beforeProbeAsync`) before `ProbeThroughTunnelAsync()` validates internet access, and `RunLocalTunnelAsync` re-enforces loopback DNS if VPN DHCP overwrites it.
   * **Virtualized Filter & VPN lists (`Controls.xaml`, `FilterTemplates.xaml`, `VpnTemplates.xaml`, `FilterViewModel.cs`)**: Virtualizes large filter/VPN catalogs (`MaxHeight="520"`, `CanContentScroll="True"`) and sorts enabled/starred filter lists first.

---  

## License

This project is licensed under the **GNU General Public License v3.0**.  
You are free to use, modify, and distribute it under the terms of the license.  
See the full [LICENSE](LICENSE) file for details.

---  

## Credits

### Baseline project

This repository is **baselined from** [pass-with-high-score/blockads-android](https://github.com/pass-with-high-score/blockads-android), created and maintained by [Nguyen Quang Minh](https://github.com/nqmgaming).

Our sincere thanks to the upstream owner for allowing this project to be forked and baselined at upstream **v7.2.2**. The original architecture, design, and code that this work started from are theirs, and the credit for that foundation belongs to them and the upstream community.

### Further development

Everything built **on top of** the v7.2.2 baseline — the enhancements, fixes, and new features added since — comes from the knowledge, innovation, and hands-on experience of this repository's owner and developer, [**yashiscool123**](https://github.com/yashiscool123).

* Upstream project: [pass-with-high-score/blockads-android](https://github.com/pass-with-high-score/blockads-android) (GPL-3.0)
* Upstream author: [Nguyen Quang Minh](https://github.com/nqmgaming)
* Further enhancements & new features: [yashiscool123](https://github.com/yashiscool123)
* Built with [Jetpack Compose](https://developer.android.com/jetpack/compose), [Koin](https://insert-koin.io/), and [Compose Destinations](https://github.com/raamcosta/compose-destinations)

---  

## Contributing

Pull requests and issue reports are welcome.  
Help us improve Sift!

### Help us translate Sift

Want to see Sift in your language?  
Open an issue or submit a PR with your translations.

---

## Star History

[![Star History Chart](https://star-history.dera.page/svg?repos=yashiscool123/Sift&type=Date)](https://star-history.dera.page/#yashiscool123/Sift&Date)
