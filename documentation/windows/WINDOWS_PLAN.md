# Windows Application Plan

**Status: approved and implemented through Stage 8 plus the remainder feature batch. Sift for Windows is version 0.2.0. This document is kept as the original design plan.**

Current features, test results and limits are in [`README.md`](README.md) and [`../../ImplementationPlan.md`](../../ImplementationPlan.md). Items that this plan deferred, such as backup format compatibility, trusted networks and an update check, are now implemented or listed as honest limits in the current README.

This plan turns the Android phone app into a Windows desktop application that keeps the Android layout, visual identity, and workflows where Windows allows, and clearly states every item that cannot be equivalent.

Related documents: [`README.md`](README.md) · [`FEATURE_INVENTORY.md`](FEATURE_INVENTORY.md) · [`SCREEN_MAP.md`](SCREEN_MAP.md) · [`ASSUMPTIONS.md`](ASSUMPTIONS.md)

---

## 1. Recommendation

### Framework: WPF on .NET 10, in C#

- **Target:** Windows 11 x64 and Windows 10 x64 (22H2), single `.exe` plus optional Windows service. Self-contained publish, so users do not install a runtime.
- **Why WPF:**
  - It runs on Windows 10 and Windows 11, has mature **per-monitor DPI scaling**, **UI Automation**, keyboard navigation, and high-contrast support.
  - The app is Material 3, not Fluent. WPF custom control templates let us reproduce the Android colors, rounded cards, pills, switches, bottom sheets, and typography without fighting a platform theme.
  - It integrates cleanly with the pieces a real ad blocker needs: a tray icon, a Windows service, named-pipe IPC, loopback DNS, WebView2, and WFP/firewall helpers.
  - The local machine already has the .NET SDK and WPF templates, so the first build and test loop is short.
- **Why not the alternatives:**
  - **WinUI 3 / Windows App SDK:** good native Windows shell, but it pushes Fluent styling and adds packaging/runtime steps. We would still replace most styles to match Material 3.
  - **Avalonia:** good cross-platform XAML choice, but this product is Windows-only for now; it adds a dependency and a less mature Windows accessibility/tooling path for this case.
  - **Electron / Tauri / HTML:** fast UI reuse, but a background DNS/firewall service, tray, UAC, and native accessibility still need a separate native layer. The existing HTML simulation is reference material, not the production UI.
  - **.NET MAUI:** its Windows target is WinUI-based and adds mobile abstractions that this desktop tool does not need.

**Windows 10 support note:** current .NET 10 documentation lists Windows 10 LTSC/Enterprise editions as supported. Windows 10 22H2 consumer is out of general support in 2026. We should test on a Windows 10 22H2 VM and treat it as best-effort. If you need a fully supported Windows 10 target, choose Windows 10 LTSC/Enterprise 2021 (21H2) or accept best-effort 22H2. Windows 11 is the primary supported target.

### Supporting stack

| Need | Choice |
|---|---|
| UI | WPF, XAML, custom Material 3 resource dictionary |
| Architecture | MVVM with `CommunityToolkit.Mvvm`; dependency injection with `Microsoft.Extensions` |
| Local data | JSON settings + SQLite (`Microsoft.Data.Sqlite`) for logs, rules, and statistics |
| DNS/filter engine | Reuse the Go `tunnel` engine through a small `blockads-engine.exe` helper (must pass a Windows build spike first) |
| In-app browser | `Microsoft.Web.WebView2` (real Edge Chromium page, not a mock page) |
| System integration | Windows service + named-pipe IPC + tray icon; system DNS changes and WFP firewall rules run with least privilege and explicit user consent |
| Tests | xUnit for logic; Windows loopback tests for DNS; FlaUI for main UI flows; manual accessibility/scale checks |

---

## 2. Scope and delivery rules

### In scope for the Windows app

- All captured phone screens and their observed states: onboarding, Home, Statistics, Logs, Filter, Firewall, Domain Rules, Settings, DNS Server, Theme & Colors, Navigation, Language, ML Domain Classifier, in-app Browser, dialogs and sheets.
- Real local settings, logs, stats, filter lists, rule storage, ML classification, and DNS filtering.
- Windows equivalents for permissions, background running, tray, files, clipboard, browser, and external links.
- English UI first; Vietnamese as the second shipped language if approved.
- A public source tree, setup/build instructions, and automated tests for the main flows.
- A final feature-by-feature comparison with Android, listing every gap.

### Out of scope unless you approve it

- Android TV module.
- Android-only surfaces: home-screen widgets, Quick Settings tile, Tasker/automation broadcasts, root/iptables mode, battery-optimization exemption, Android system share sheet.
- Play Store or F-Droid distribution.
- Android backup format compatibility on day one.
- Features that need a third-party account or paid service (for example ProtonVPN login) unless credentials and API use are authorized.
- Silent or unsigned self-updates.

### Rules that protect truthfulness

1. **No mock behavior in a release build.** If the engine or a feature is not implemented, the UI shows an honest unavailable/setup state. Fixed sample numbers are never shown as real data.
2. Sample/demo data is allowed only in test builds behind a visible “Demo data” banner.
3. The app never changes system DNS, installs a service, or applies firewall rules without showing what will change and asking for consent through UAC.
4. Remote endpoints are used only when they are authorized and available. Missing authorization is reported as a gap.
5. The final report will say which features were run and checked on Windows, and which were only built or not tested.

---

## 3. What can be reused and what must be new

| Android capability | Existing code / source | Windows plan | Expected parity |
|---|---|---|---|
| DNS filtering, block responses (`0.0.0.0`, NXDOMAIN, REFUSED), SafeSearch, YouTube restricted mode | Go `tunnel` package (`StartStandalone(port)` serves loopback DNS on 127.0.0.1) | Build `blockads-engine.exe` from the Go code; implement the `DomainChecker`/log callbacks in the helper or bridge them to C# over IPC; IPC uses an authenticated named pipe | Real, if the Windows build spike succeeds. It is not yet verified. |
| DNS transports (Plain, DoH, DoT, DoQ, ODoH, DNS Stamps) | Go `tunnel` resolver | Reuse inside the helper; expose provider config through IPC | Real after the build spike and tests |
| Filter list parsing and compiled tries | Go trie + Android/Kotlin filter compiler | New C# downloader/normalizer; compile directly to Go trie/bloom files or an engine-native format; reuse rule syntax and categories | Real; list licenses and default sources need approval |
| ML Domain Classifier | Pure Kotlin in `shared/.../ml/` (token tables, thresholds, DGA scoring, dynamic-rule cap, exception rules) | Port to C# with the same token weights/thresholds and tests derived from the Kotlin test vectors | Real; parity must be proven by tests |
| Domain rule validation, rule presets, import parsing, SNI rule model | Kotlin `domainrules` and `RulePreset.kt` | Port to C#; keep the same syntax and preview format | Real for parsing/validation; enforcement depends on the engine |
| Logs and statistics | Room DB, Kotlin view models | New SQLite schema fed by real engine events; no synthetic seed data | Real |
| Firewall (per-app block, schedules, port rules) | Android UID rules inside VpnService/tunnel | New Windows service using WFP filters for apps and ports. Wi-Fi and Ethernet are the network types; mobile data is usually absent on PCs | Partial: Windows network attribution and “mobile data” differ from Android |
| Default `VpnService` system-wide tunnel | Android `VpnService`/TUN | Closest equivalent is a local DNS engine + system DNS set to loopback, with WFP to reduce bypass. Optional Wintun full-tunnel is a later research item | **Different mechanism, not byte-for-byte equivalent.** Apps using their own DoH can bypass plain DNS unless blocked |
| HTTPS Filtering (MITM, CA install, cosmetic/scriptlet injection) | Go MITM + Android certificate wizard | Windows proxy + user certificate store could reuse protocol code, but trust, proxy settings, and per-app coverage are different | Deferred; mark partial/unavailable until built and tested |
| WireGuard / custom VPN profiles | Go tunnel + Android VPN service + credentials | Imported `.conf` WireGuard and `.ovpn` OpenVPN profiles now run through installed Windows clients; Android's built-in tunnel service and per-app routing stay Android-only | Partial: custom profile import added; no bundled tunnel or kill-switch |
| In-app Browser | Android WebView, rules, element picker, PiP | WebView2 with real page loading; block requests using engine rules. Cosmetic hiding, scriptlet injection, element picker, and PiP parity need separate work | Partial in early stages; real browsing is not mocked |
| Test Ad Blocking, Telegram, Sponsor, Reddit, Telegram links | Android external intents | Open in the default browser only after a click | Direct |
| DNS leak test / GeoIP / ping benchmark | `edge-dns.pwhs.app`, GeoIP GitHub releases, TCP/DoH benchmarks | Reuse only if endpoints are authorized; otherwise implement ping/fastest DNS only and show leak test unavailable | Partial until approved |
| Update checks | GitHub releases / Play in-app update | GitHub Releases metadata and signed installer or MSIX; no silent unsigned install | New; release channel needs a decision |
| Crash reporting | Opt-in Sentry with a build-specific DSN | Off by default. Use a separate Windows DSN only if you provide/authorize one; otherwise local diagnostic export only | Decision needed |
| Export / import backup | Android JSON backup with optional passphrase encryption | New Windows JSON export with optional AES-256-GCM encryption. Do not claim Android backup import until the format is reviewed and tested | Partial; cross-platform import is a separate task |
| Trusted Wi-Fi networks | Android Wi-Fi SSID | Windows network list; SSID may need location permission on Windows 11; manual SSID entry as fallback | Partial, needs validation |
| App Management / usage stats | Android usage stats and package access | List installed apps; per-app DNS/usage attribution is limited without ETW/WFP work | Gap until designed; not faked |
| App icon and launcher assets | Repository icons under GPL-3.0 project; launcher art | Use only after brand permission is confirmed; otherwise use a distinct placeholder name/icon | Blocked on permission |

### Engine feasibility note

The Go `tunnel` package includes a loopback DNS server (`StartStandalone`) and the local Go toolchain is 1.27.4 on Windows. The root package does not import Android APIs, but the module includes Android/gomobile tooling and Wintun, and callbacks are designed for Kotlin/JNI. **I will not claim the engine works on Windows until Stage 2 builds it and passes loopback DNS tests.** If the spike fails, the fallback is a new C#/Go DNS proxy using the same public suffix/blocklist data and rule behavior; the affected parity must be re-assessed.

---

## 4. Windows UI and UX plan

### 4.1 Window and layout

- Default window: **1180 × 820 DIP**, remembers size/position, minimum **400 × 640 DIP**.
- Use the native Windows title bar so Snap, accessibility, and multi-monitor behavior work. The app content keeps the Android top app bars below it.
- Match the Android breakpoint: below **600 DIP** width, use compact layout and bottom navigation; at **600 DIP or wider**, use a navigation rail plus expanded layouts.
- Expanded layouts:
  - **Home:** two independently scrolling panes, hero 44% and stats 56%.
  - **Settings:** list 45% and detail 55%.
  - **Filter:** list and detail side by side.
- Other screens use a centered content column with a sensible maximum width (about 760–840 DIP) so forms and lists do not stretch across an ultrawide monitor.
- **No phone frame** and no desktop control panel in the production app. The existing HTML simulation remains a separate reference artifact.
- Bottom sheets stay bottom-anchored with a maximum width of **560 DIP** and the same rounded top corners. Confirmation/input dialogs are centered, maximum width **400 DIP**. Focus moves into the sheet/dialog and returns to the trigger on close.

### 4.2 Visual identity

Use the source design tokens as the single source of truth, then compare each screen against the emulator screenshots.

- **Theme modes:** System, Light, Dark, OLED, matching `Theme.kt`.
- **Colors:** light background `#F6F8FA`, surface `#FFFFFF`, variant `#EFF2F5`, primary `#238636`; dark background `#0D1117`, surface `#161B22`, variant `#21262D`, primary `#39D353`; OLED background/surface `#000000`; text, error, and secondary colors from `Color.kt`/`Theme.kt` (full table in the inventory).
- **Accents:** green (default), blue, purple, orange, pink, teal, grey, plus custom color. Dynamic (Material You) maps to the **Windows accent color**, because Windows has no Android wallpaper palette; this mapping is shown in Settings so the user is not misled.
- **Typography:** bundle **Roboto** (Apache 2.0, with its license notice) for Android-like text, fall back to **Segoe UI Variable** / **Segoe UI** for glyphs Roboto lacks. Use the source type scale (display 57/64 through label 11/16) in DIP, with proper line height and weights. Text wraps instead of clipping at large sizes.
- **Shapes:** cards 14–20 DIP radius, inputs 14, buttons 12–18, chips pill, dialogs 24, sheets 26 top corners.
- **Spacing:** 4 DIP base grid; 16–24 DIP screen padding; 10–12 DIP gaps between cards; 48 DIP minimum primary touch/click target where practical, never below 40 DIP.
- **Icons:** convert the existing vector drawables to XAML paths where license/attribution allows. Use Material Symbols (Apache 2.0) for missing common icons. Keep icon-only buttons supplied with tooltips and accessible names.
- **Color-coded icon tiles** in Settings (blue DNS, orange response type, purple lightweight, teal ML, blue auto-reconnect, green SafeSearch, red YouTube, etc.) match source/screenshots.
- **Motion:** 150–220 ms fades/slides for screen changes, sheets, and theme cross-fade. Respect both the in-app **Reduce Motion** setting and Windows animation settings. No motion is required to understand state.
- **State illustration:** Home’s central control and ambient background change with disconnected / connecting / connected / stopping states. Do not show “Protected” until the engine is actually running and the chosen protection mode is active.

### 4.3 Android-to-Windows interaction mapping

| Android | Windows |
|---|---|
| Tap | Left click; touch and pen also work |
| Scroll | Mouse wheel, trackpad, scrollbar, Page Up/Down |
| Long press / swipe | Visible action button, context menu, or overflow menu; required actions are never gesture-only |
| Back arrow / system Back | Visible Back button, `Alt+Left`, or mouse back button; `Esc` closes the top sheet/dialog first; Back from a non-Home tab root goes to Home |
| Text fields | Native text input; `Ctrl+A/C/V/X/Z`, selection, IME support; Enter submits where the form allows |
| Chips/tabs | Standard clickable controls with arrow-key roving focus where they form a group |
| Bottom sheet | Bottom sheet capped at 560 DIP; animated slide; close by button, `Esc`, or backdrop click |
| Toast/snackbar | In-window snackbar/toast with screen-reader announcement; Windows toast only for background events the user enabled |
| Clipboard | Windows clipboard with clear paste action; no background reads |
| File picker / share | Windows Open/Save dialog; “Open with” association for `.conf`/`.txt` import only if approved; no automatic share |
| External link | Default browser after a click |
| Android permission dialog | UAC elevation for service/DNS/firewall changes, Windows notification settings, Windows location settings for Wi-Fi SSID; explain each request first |
| Foreground notification | Tray icon with state menu; optional Windows notifications when enabled |
| Android back stack | Per-tab navigation stacks with breadcrumb/back behavior matching source |

### 4.4 Keyboard and shortcuts

- `Tab` / `Shift+Tab` move through controls in visual order; focus is always visible.
- `Enter` / `Space` activate the focused button, switch, chip, or list row.
- `Esc` closes a dialog/sheet; if none is open, returns from a detail screen when safe.
- `Alt+Left` goes back; `Alt+Right` goes forward only if forward history exists.
- `F6` moves focus between navigation rail and main content.
- `Ctrl+1` … `Ctrl+5` select the five main tabs; `Ctrl+,` opens Settings; `Ctrl+F` focuses list search where a search control exists.
- No shortcut performs a destructive or system-changing action without the normal confirmation.

### 4.5 Accessibility target

Target **WCAG 2.1 AA** and Windows UI Automation:

- Every control has an accessible **Name**, **Role**, **State**, and **HelpText** where needed. Decorative icons are hidden from the accessibility tree.
- Icon-only buttons have tooltips and names (“Search”, “Statistics”, “Logs”, “Edit dashboard”).
- Toggles expose On/Off state; switches use `ToggleButton`/`CheckBox` peers, not custom shapes without peers.
- Charts have a text summary and a data-table alternative; do not rely on color alone for Allowed/Blocked or enabled/disabled.
- Dialogs trap focus while open, set the initial focus to a sensible control, and restore focus on close. Toasts and validation errors use live-region announcements.
- High Contrast mode maps surfaces/text to system colors; custom Material colors are not forced over High Contrast.
- Text remains usable at **200% text size** and **200% display scaling**; layouts wrap/scroll instead of clipping.
- Test with keyboard only and with **Narrator**; record gaps honestly.
- Respect reduced motion and avoid flashing/rapid animations.

### 4.6 Loading, empty, error, offline, and validation states

Every list or remote action must have defined states before it ships:

| State | Behavior |
|---|---|
| First run / no logs | Show zero counts, empty-state copy and next action. Never show Android sample values |
| Loading lists / filter update | Disable duplicate action, show inline progress or skeleton, keep the rest of the screen usable |
| Offline / DNS lookup fails | Show “You appear to be offline” or the real error, offer Retry; cached rules continue to work; no endless spinner |
| Filter download / parse failure | Keep the last good compiled list, show a clear failure with Retry and source URL; never silently replace working rules with empty rules |
| Empty search / filter | Distinct empty state (“No matches”) and one-click Clear |
| Validation | Inline error adjacent to the field, `aria`-equivalent Automation help text, focus moves to the first invalid field; Save stays disabled or blocked; as in the captured Add Domain flow |
| Destructive action | Confirm dialog for clear logs, reset settings, delete rule/profile; Undo where the Android app offers it |
| Permission / elevation denied | Explain which feature is unavailable, keep the app usable in read-only/local mode, offer a Retry |
| Service stopped / crashed | Tray state changes to Off/Error; show a banner with Restart; restore previous DNS backup only after checking it is safe |
| Theme or language change | Apply immediately; if a language is not available, do not list it as translated |

### 4.7 System safety and privacy

- **System DNS modification:** read current per-adapter DNS, save a backup, set loopback only after explicit confirmation, and restore on disable, service stop, app uninstall, and reboot recovery. Show the adapter and DNS values before applying.
- **Service:** a Windows service is needed for background protection and system changes. Installation and start use UAC. The UI never asks for full-time admin rights when not required.
- **DNS bypass:** apps with built-in DoH can bypass loopback DNS. The plan must not say “system-wide” without this caveat unless a WFP/DoH-blocking layer is active and tested.
- **Secrets:** WireGuard keys, proxy passwords, Proton credentials, backup passphrases, and update tokens never go to logs. Store secrets with Windows DPAPI or Credential Manager. Settings export excludes secrets unless the user chooses an encrypted export.
- **Telemetry:** off by default. No sample or mock crash data is sent. A Windows Sentry DSN requires a separate decision.
- **Local data:** `%LOCALAPPDATA%\BlockAds\` for user settings/logs/filter cache; machine-wide service config under `%PROGRAMDATA%\BlockAds\` with restricted ACLs. A “Clear logs” action removes rows, not hidden copies.

---

## 5. Proposed solution architecture

```text
BlockAds.sln
├─ src/Sift.Desktop/          WPF app: views, view models, navigation, design system
├─ src/Sift.Core/             Domain models, settings, rule parser, ML port, stats, filter compiler
├─ src/Sift.App/              Application services, use cases, IPC clients, update checks
├─ src/Sift.EngineBridge/     Named-pipe contract and process/service client
├─ src/Sift.Service/          Optional Windows service: DNS helper, system DNS, WFP, recovery
├─ native/blockads-engine/        Go helper built from the existing tunnel code
├─ tests/Sift.Core.Tests/     xUnit unit tests (ML parity, parsing, settings, validation)
├─ tests/Sift.Engine.Tests/   Loopback DNS + engine integration tests
└─ tests/Sift.Ui.Tests/       FlaUI smoke tests for main user flows
```

Key boundaries:

- UI talks to application services; it never edits SQLite files, DNS settings, or firewall rules directly.
- The engine helper and service expose a small versioned contract (status, start/stop, settings, rule reload, stats/log stream, errors). IPC is local-only and authenticated with a per-install/per-launch token.
- Engine events are appended to SQLite in batches; UI updates come from the same event stream, so Home, Statistics, and Logs agree.
- Rules are compiled atomically: build a new snapshot, validate it, then swap. A failed update keeps the previous snapshot.
- Every long-running action reports progress and cancellation where appropriate.

---

## 6. Staged implementation

Each stage ends with a build, tests, and a short demo I can show you. I do not move to the next stage until the current one passes.

| Stage | Deliverable | What is real at the end | Exit check |
|---|---|---|---|
| **0. Approval** | This plan accepted; decisions in `ASSUMPTIONS.md` answered | Nothing built | You approve framework, scope, brand, and defaults |
| **1. UI foundation** | Solution skeleton; Material 3 design system; shell; onboarding; Home; Statistics; Logs; Filter; Firewall; Domain Rules; Settings; DNS/Theme/Navigation/Language/ML screens; dialogs/sheets; local settings persistence | Real navigation, state, validation, themes, accessibility, and local storage. Protection and network-dependent actions show honest “Not connected / Setup required” states. **No claim of ad blocking yet.** | `dotnet build` passes; xUnit tests; FlaUI smoke for navigation/onboarding/Add Domain/theme; visual review against screenshots; keyboard + Narrator check |
| **2. Core engine (local)** | Windows build of Go engine spike; loopback DNS server; filter download/compile from approved sources; rule parser/presets; ML port with parity tests; SQLite logs/stats; DNS provider configuration | Real filtering through a local DNS endpoint on a high port; real query logs/stats; real ML decisions and exceptions; status clearly says “Local test mode” until system DNS is connected | Loopback integration tests for allow/block/NXDOMAIN/REFUSED/Custom IP/SafeSearch/ML; ML parity suite passes; offline/update failure tests |
| **3. System protection** | Windows service; UAC install/uninstall; system DNS backup/apply/restore; tray; startup option; real pause/resume; filter auto-update; DNS ping/fastest; offline handling | Real system-wide DNS filtering on chosen adapters with documented DoH-bypass caveat; crash/reboot recovery; no sample data | Test on a Windows VM: install, enable, browse, disable, uninstall, restore DNS, reboot. Rollback test for abrupt service stop |
| **4. Rules, import/export, DNS** | Saved Domain Rules and all edit flows; import file/clipboard/text; presets; Rule Guide; reorder; SNI model (storage only unless proxy exists); export/import settings with optional encryption; log retention/clear/export; GeoIP; DNS leak test only if endpoint is authorized | Real CRUD and backups; real import with duplicate/error reporting; DNS benchmark results | Unit + UI flow tests; import/export round trip; encrypted export test; no secrets leak |
| **5. Firewall and browser** | WFP-based per-app blocking and port rules; app list; schedule; Trusted networks; App Management limited to what Windows exposes; WebView2 browser with request blocking and source info/shield/menu | Real per-app firewall where WFP works; real browsing; labels on differences (no mobile data, usage limits) | Admin VM tests for firewall allow/block/port rules; browser offline/error tests; accessibility check |
| **6. Advanced modules and release** | HTTPS Filtering, Proxy & VPN, Tailscale only after separate design/approval; installer/signing; update channel; polished accessibility, localization (EN/VI), performance; final comparison | Only features tested on Windows are called complete | Full regression, clean-VM install/uninstall, signed build if certificate is provided, final feature-by-feature report |

### Test plan for main user flows

1. **First run:** onboarding pages → DNS choice → honest permission/elevation steps → Get Started → Home unprotected → enable protection → protected/error path.
2. **Home:** toggle, connecting/stopping/failure, edit widgets, open Statistics/Logs/Browser, tip dismiss.
3. **Statistics and Logs:** real data appears after test DNS queries; filters, log detail, clear/retention, empty states.
4. **Filter:** list, search, chips, star, detail, enable/disable, update success/failure/offline, stale-list retention.
5. **Firewall:** enable, search, tabs/chips, app rule, counts, port rules, permission-denied state.
6. **Domain Rules:** Add Domain validation, save/edit/delete, per-app target, import with mixed valid/invalid lines, presets, guide search, SNI storage.
7. **Settings:** DNS selection/response type, Theme & Colors, Navigation, Language, ML enable/pause/resume/exceptions/dynamic rules, backup/export/import, reset/clear confirms.
8. **Browser/external links:** real WebView2 navigation and error page; request blocking count; external links open only on click.
9. **Accessibility and scaling:** keyboard-only path for each main flow, Narrator labels for controls/sheets, 200% text, 150% and 200% display scaling, High Contrast, Reduce Motion.
10. **Recovery:** kill service/engine while protection is on; DNS is restored or safely reapplied; restart recovers; no orphan rules after uninstall.

Automated tests never make real purchases, send messages, or open external accounts. System integration tests run on a disposable Windows VM with admin rights.

---

## 7. Known risks and limits

| Risk / limit | Effect | Mitigation |
|---|---|---|
| Go engine Windows build may fail or need changes | Core filtering would not be ready at Stage 2 | Build spike first; fallback to a new helper; never fake engine status |
| DoH/DoH3 bypasses plain DNS | Some apps/browsers can bypass loopback DNS | WFP/DoH-blocking design; do not overclaim protection until tested |
| Per-app firewall attribution differs from Android UID | Firewall/App Management cannot match Android exactly | WFP by app path/SID; remove “mobile data” or map it clearly; mark gaps in final comparison |
| HTTPS filtering trust on Windows differs | Certificate installation and pinning behavior change | Defer; separate design with explicit trust prompts |
| VPN/proxy/Tailscale features need tunnel drivers | Large scope and admin complexity | Keep out of first release unless prioritized; mark unavailable |
| Windows 10 end-of-support status | Security and runtime support limits | Test on Win10 22H2; recommend Win11; choose LTSC/Enterprise if full support is required |
| Brand/trademark permission is unconfirmed | Cannot ship original name/icon yet | Use placeholder branding until you confirm; GPL-3.0 license/attribution stays |
| Filter list and endpoint licenses | Default lists or APIs may not be usable | Review each source license; require authorization for app-specific endpoints; ship only approved defaults |
| Accessibility of custom Material controls | Custom templates can lose UIA behavior | Use standard WPF peers, automation names, keyboard tests, Narrator checks |

---

## 8. What I need from you to start Stage 1

Please answer the items in [`ASSUMPTIONS.md`](ASSUMPTIONS.md), especially:

1. **Framework:** approve WPF on .NET 10, or name your preferred framework.
2. **Windows targets:** confirm Windows 11 x64 + Windows 10 22H2, or specify LTSC/Enterprise/Arm64.
3. **Branding:** confirm that you have permission to reuse the **BlockAds name, shield logo, and app icon**; otherwise I will use a neutral placeholder name/icon.
4. **Scope order:** confirm the stage order, especially whether Firewall/WFP and the advanced Proxy/VPN/HTTPS/Tailscale modules should stay in the first release or be deferred.
5. **Backend authorization:** confirm whether `complier.pwhs.app`, `edge-dns.pwhs.app`, the default filter list endpoints, and GitHub release endpoints may be used by the Windows app.
6. **Language:** confirm English + Vietnamese for the first release.
7. **Brand text:** the request calls the app “YS BlockAds”; the repo/app name is “BlockAds”. Tell me which name the Windows app should display.

After approval, I will start with **Stage 1: UI foundation** (solution skeleton, design system, shell, and captured screens), not the whole app at once.
