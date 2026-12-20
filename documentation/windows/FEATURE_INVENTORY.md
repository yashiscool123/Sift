# Feature and Screen Inventory — Windows Port Baseline

**Historical Stage 1 reference inventory for the Windows version of the Android app. The current Windows feature list is in [`README.md`](README.md), and the implementation status is in [`../../ImplementationPlan.md`](../../ImplementationPlan.md).**

## Reference and evidence

| Item | Value |
|---|---|
| Reference app | BlockAds / YS BlockAds, phone module, version 8.4.0 (versionCode 86) |
| Reference device | Emulator `sle-test`: Pixel 5 profile, Android 14 / API 34, 1080×2340, x86_64, `app.pwhs.blockads` |
| Screenshots | [`../screenshots/`](../screenshots/) — 54 documented emulator captures |
| Recording | [`../walkthrough/blockads_walkthrough.mp4`](../walkthrough/blockads_walkthrough.mp4) — 163.7 s, 720×1560, with [`../walkthrough/INDEX.md`](../walkthrough/INDEX.md) |
| Earlier exploration | [`../INVENTORY.md`](../INVENTORY.md), [`../TEST_CHECKLIST.md`](../TEST_CHECKLIST.md), [`../ASSUMPTIONS_LIMITATIONS.md`](../ASSUMPTIONS_LIMITATIONS.md), and the browser simulation in [`../simulation/`](../simulation/) |
| Source inspected | `app/src/main/java/app/pwhs/blockads/ui/` (35 screen composables), `HomeApp.kt`, `NavigationKey.kt`, `BottomBarScreen.kt`, `AndroidManifest.xml`, `ui/theme/*`, `settings/component/*`, `domainrules/data/RulePreset.kt`, `tunnel/`, `shared/.../ml/` |
| Out of scope here | `blockadstv` TV module and the separate Windows plan to reproduce TV navigation. The phone app is the reference unless you say otherwise. |

Coverage labels used below:

- **Captured** — seen on the emulator and shown in a screenshot or recording.
- **Partial** — some states or UI were captured; other parts are known only from source.
- **Source-only** — present in Android source, not opened or captured during the safe emulator session.
- **Not reached** — runtime/loading/error/edge state that was not observed. It must not be presented as verified behavior.

## 1. Shell, navigation, and global behavior

### 1.1 Main shell

- Five bottom destinations: **Home · Filter · Firewall · Domain Rules · Settings** in the captured build.
- The second destination is configurable in source (`BottomBarScreen.resolveBottomBarScreens`): **Filter** or **Proxy**. Auto uses Filter for non-store builds and Proxy for store builds. The captured debug build showed Filter.
- Bottom navigation can be shown with or without labels, as a floating capsule, and as a bottom bar or left/right rail on wide windows (`AdaptiveNavigation.kt`).
- Source breakpoints: expanded layout at window width ≥ 600 dp, or landscape width ≥ 840 dp. The rail drops labels when window height is below 480 dp.
- On wide layouts, Home switches to two panes (hero 44%, stats 56%). Settings switches to list/detail panes (list 45%, detail 55%). Filter has a wide list/detail state.
- Some screens hide the bottom navigation and use a back arrow: Statistics, Logs, Filter detail, Port Rules, Browser, and Settings sub-screens on compact windows.
- Back from a non-Home tab root returns to Home instead of exiting (`BackHandler` in `HomeApp.kt`).
- Source has separate back stacks per bottom tab.

### 1.2 Home toolbar

| Control | Action | Evidence |
|---|---|---|
| Test Ad Blocking (ad-block icon) | Opens an external test page; captured handoff to system WebView Browser Tester at `https://adblock.turtlecute.org/` | Captured `20_test_ad_blocking.png` |
| Telegram (paper plane) | External Telegram community link | Captured icon; external destination source-only |
| Browser (globe) | Opens in-app Browser at the default URL (`https://m.youtube.com`) | Captured `21_browser.png` |
| Statistics (bar chart) | Opens Statistics | Captured `22_statistics.png` |
| Logs (history/document) | Opens Logs | Captured `24_logs.png` |
| Edit (pencil) | Enters dashboard edit mode | Captured `26_dashboard_edit.png` |

## 2. Launch, onboarding, and permissions

| ID | Screen / state | Navigation | Observed | Source details / gaps |
|---|---|---|---|---|
| L1 | Splash / startup | App launch | Not captured; app opened directly on onboarding page 1 after data clear | `SplashScreen.kt`, `SplashKey`; resolves preferences and routes to onboarding or Home |
| L2 | Onboarding 1/7 — Block Ads Smartly | First launch | Shield icon, title, privacy promise, pager dots, Next, Skip; `onboarding_1.png` | Copy and layout match capture closely |
| L3 | Onboarding 2/7 — DNS choice | Next | System Default (recommended), AdGuard DNS, Cloudflare DNS, Google DNS in first viewport; more list rows below; `onboarding_2.png` | DNS list reuses provider catalog |
| L4 | Onboarding 3/7 — VPN permission | Next | Key icon, local-VPN explanation, status “Permission granted” already shown; `onboarding_3.png` | Android VPN consent dialog itself was not reached; real consent UI is not verified |
| L5 | Onboarding 4/7 — Notifications | Next | Notification explanation, “Allow Notifications”; `onboarding_4.png` | Android runtime notification permission; captured later as system dialog `03_after_toggle.png` |
| L6 | Onboarding 5/7 — Keep protection running | Next | Battery optimization explanation and “Disable Battery Optimization”; `onboarding_5.png` | Android battery-optimization exemption dialog not captured |
| L7 | Onboarding 6/7 — Help improve BlockAds | Next | Crash-report opt-in: “Yes, help improve BlockAds” and “No, thanks”; `onboarding_6.png` | Explicit opt-in; no telemetry in the Windows plan unless a separate DSN/consent exists |
| L8 | Onboarding 7/7 — You’re Now Protected! | Next | Completion card with “Get Started”; `onboarding_7.png` | Finishes onboarding and opens Home |
| L9 | VPN consent | Tap central power button when unprotected | Not captured; permission was already granted on the emulator | Android `VpnService.prepare`; Android-only. Windows equivalent needs a separate design (see plan) |
| L10 | Notification permission prompt | After enabling protection | Android dialog “Allow BlockAds to send you notifications?”; `03_after_toggle.png` | Android-only; Windows notifications use OS settings, no runtime prompt |
| L11 | Battery optimization / crash reporting prompts | Onboarding actions | Onboarding pages captured; system prompts not captured | Battery optimization is Android-only |

## 3. Home and dashboard

| ID | Feature / state | Observed | Source details / gaps |
|---|---|---|---|
| H1 | Unprotected / protected Home | Unprotected `02_home.png`; protected/connecting `04_home_protected.png` | States: disconnected, connecting, connected, stopping; ambient background changes with state |
| H2 | Power control and routing mode | Central circular power control; “Local VPN” pill | `RoutingModeBottomSheet` in source; modes include VPN and Root Proxy. Root mode is Android-only and not available on stock Windows |
| H3 | Status header and feature chips | “Protected”, “Your device is protected from ads”, local VPN/DNS/firewall badges | Source chips: DNS protocol, HTTPS filter, Tailscale, Firewall, filter rules, tunnel mode; chips navigate to their features |
| H4 | Overview cards | Total Queries 285, Blocked 229, Block Rate 80.4%, Filter Rules 135.6K in capture | Values are live Android session data, not fixed Windows defaults |
| H5 | Daily / activity widgets | Traffic and progress widgets visible in capture | Source also includes hourly/daily charts, network speed, protection uptime, top blocked domains, recent blocked, top apps, security shield info, proxy tunnel info, block reasons, top countries |
| H6 | Tip card | “Tip 1/2 — Background Activity” with Dismiss / Allow and pager dots `04_home_protected.png` | Other tips exist in source; behavior depends on feature state |
| H7 | Edit dashboard | Red Remove badges on widgets, OK top right `26_dashboard_edit.png` | Source supports add, remove, and move/reorder; add/reorder was not captured |
| H8 | Loading / filter failure | Not captured | Source has loading state, skeleton components, and filter-load failure state |
| H9 | Warnings and banners | Not captured | Source has Private DNS warning, VPN revoked warning, update banner, VPN conflict dialog |
| H10 | Blocked-domain actions | Not captured | `BlockedDomainActionSheet` and `BlockedDomainActionSheet` handler: whitelist, wildcard whitelist, custom block rule, view in logs |
| H11 | Milestone sheet, rate-app prompt, Outline key dialog | Not captured | Source-only components under `ui/home/component/` |
| H12 | Pause / trusted-network state | Not captured | Source shows paused-by-trusted-network state and SSID |

## 4. Statistics

| ID | Feature | Observed | Source details / gaps |
|---|---|---|---|
| S1 | Overview | All Time Queries 285, All Time Blocked 229, Today Queries 285, Today Blocked 229, Block Rate 80.4%; `22_statistics.png` | Values come from real Android logs |
| S2 | Activity chart | Range tabs 24 Hours, 7 Days, 4 Weeks, 12 Months; Zoom Out / Zoom In; `22_statistics.png`, `23_statistics_scroll.png` | Chart library in Android; Windows needs an accessible custom chart/table |
| S3 | Traffic Destinations | Russia 10 (83.3%), China 2 (16.7%), 12 queries; `23_statistics_scroll.png` | Country data depends on GeoIP database; GeoIP is a separate Settings item |
| S4 | Reasons for Blocking | Header “243 blocked”; rows below fold not captured | Source has category breakdown; category values were not captured |
| S5 | Drill-down to filter detail | Not captured | Source can navigate to filter detail from statistics |
| S6 | Empty / loading state | Not captured | Must show zero-state on fresh Windows install, not the Android sample numbers |

## 5. Logs

| ID | Feature | Observed | Source details / gaps |
|---|---|---|---|
| G1 | Filters | Segmented All / Blocked / Allowed; chips All Time and All Apps; `24_logs.png` | App filter bottom sheet, search query route parameter in source; search UI not captured |
| G2 | Request cards | IP/domain, app name, time, protocol, `http3` chip, Allowed/Blocked status, per-row Block/Unblock; `24_logs.png` | Captured rows include `34.8.226.60`, `2a02:6b8:a::a:443`, Unknown / WebView Shell |
| G3 | Log detail sheet | Value/status, Query Type, Response Time, Time, App, Resolved IP, Blocked By, “Block this domain”; second action below fold; `25_log_detail.png` | Source has full action set and domain detail sheet |
| G4 | Clear logs / retention | Not captured | Confirm clear dialog, log retention dialog, auto-delete setting in source |
| G5 | Export / HTTP debug logs | Not captured | `DnsLogExporter`, `HttpDebugLoggerSheet`, Privacy export logs exist in source |
| G6 | Empty / error state | Not captured | Must exist for fresh install and missing logs |

## 6. Filter

| ID | Feature | Observed | Source details / gaps |
|---|---|---|---|
| F1 | Filter Setup list | Five built-in cards in capture: EasyPrivacy, StevenBlack Unified, 1Hosts (Lite), ABPVN, ABPVN List; description, rule count, last update, source URL, star; `05_filter.png` | README describes a larger catalog (135+ built-in lists) and source has catalog/fetch support; only captured cards are verified visually |
| F2 | Chips and search | Chips All, Starred, Ad Blocking; search icon in top bar; `05_filter.png` | Search overlay/result state not captured |
| F3 | Filter detail | EasyPrivacy: enabled, description, Built-in, 51.7K Rules, last updated, source URL, Update, breakdown (DNS Domains, IP & CIDR, Cosmetic Hiding, CSS Injection, Scriptlets, URL Path Blocks); `38_filter_detail.png` | Other filter counts are not captured |
| F4 | Enable / disable, update | Toggle and Update button visible | Update progress/error/success not captured; update was not tapped |
| F5 | Add custom filter / catalog / tags | Not captured | Source: `AddFilterBottomSheet`, `FilterCatalogDialog`, `CreateFilterTagDialog`, custom filter API `complier.pwhs.app` |
| F6 | Filter overlap | Not captured | `FilterOverlapScreen` in source; compares and can share a combined list |
| F7 | Edit / delete filter | Not captured | Source detail view model has edit dialog |

## 7. Firewall

| ID | Feature | Observed | Source details / gaps |
|---|---|---|---|
| W1 | Master switch and disabled state | “Firewall / Disabled”, master switch off, Ask when app connects, User Apps (3) / System Apps (34), chips All / Blocked (0) / Allowed (3), app rows; `06_firewall.png` | Master switch changes subtitle to blocked-app count and shows Home badge |
| W2 | Enabled state | Switch green, “0 apps blocked”; `42_firewall_enable.png`, `45_firewall_enabled.png`, `46_firewall_on.png` | — |
| W3 | Search | Search icon opens “Search apps…” field; `45_firewall_enabled.png` | Filters live in capture/source |
| W4 | System Apps tab | `44_firewall_system_apps.png`; Android Services Library, Android System, WebView, Bluetooth, Calendar, Calendar Storage visible | Full 34-app list and lower rows not captured |
| W5 | App config sheet | Tap app row: app icon/name/package, open app-info icon, Configure Rule, Block Wi-Fi, Block Mobile Data, Schedule; `07_firewall_app_dialog.png` | Lower part of sheet not captured; source includes Done/Save and Delete rule, schedule time picker |
| W6 | Overflow menu | Not captured | Source `FirewallTopBar.kt`: Port Rules, Refresh apps, enable all user/system apps, reopen prompts |
| W7 | Port Rules | Not captured | `PortRulesScreen` and Add port rule dialog in source |
| W8 | Runtime permission prompt | Not captured | `FirewallPermissionDialog` / `FirewallPromptReceiver`; requires an app connection prompt on Android |
| W9 | Network column header / mobile data | Captured as Block Wi-Fi and Block Mobile Data | Windows PCs usually have Wi-Fi and Ethernet, not mobile data; mapping must be explicit |

## 8. Domain Rules

| ID | Feature | Observed | Source details / gaps |
|---|---|---|---|
| D1 | Whitelist, Blocklist, SNI Proxy tabs | Empty states for all three; `08_domain_rules.png`, `11_domain_blocklist.png`, `12_sni_proxy.png` | Tab search field, `0 rules` count; SNI tab has “Add YouTube Preset” |
| D2 | Toolbar | Quick Rule Presets, Reorder priority, Rule Guide, Import icons; `08_domain_rules.png` | Reorder sheet not opened/captured |
| D3 | Add Domain form | Cancel/Save, Filter Rule, Type dropdown `HOST-SUFFIX`, Param, Policy chips REJECT / REJECT-DROP / DIRECT / PASS / PASS-RULE / PROXY, target app All apps (Global), live rule preview; `09_add_domain.png` | Type options, Target App picker, rule-form states not fully captured |
| D4 | Add Domain validation | Save with empty Param creates nothing and shows an error state; `10_add_domain_validation.png` | Inline error text was not exposed in the UI tree in capture; treat red field + blocked save as verified |
| D5 | Saved rule list, edit, delete | Not captured | Source has rule rows, edit/delete dialogs, enabled/disabled state, per-app rules |
| D6 | Quick Rule Presets | 7 packs visible in capture (QUIC, STUN/WebRTC, DoT, Loopback, DoH/DNS bypass, Telemetry & Analytics, Social Trackers) and “Add 0 rules”; `39_rule_presets.png` | Source has 12 presets including OEM telemetry, crypto miners, allow LAN, allow system push, allow BitTorrent |
| D7 | Rule Guide | Search, categories, cards for HOST-SUFFIX, HOST, etc.; `40_rule_guide.png` | Source says 43 filters; only a subset was captured |
| D8 | Import | Whitelist/Blocklist selector, Import from File, Paste from clipboard, domain text box, Import; `41_rule_import.png` | Import success/error/duplicate states not captured |
| D9 | Rule type picker / app multi-picker / edit rule dialogs | Not captured | Source: `RuleTypePickerSheet`, `AppMultiPickerBottomSheet`, `EditDomainDialog`, `EditFilterRuleDialog`, `AddFilterRuleDialog` |
| D10 | SNI proxy add/edit and presets | Not captured | Source supports YouTube and Reddit presets in `AddEditSniProxyRuleDialog`; requires route/SNI proxy behavior on Windows |

## 9. Settings and sub-screens

Main Settings sections were scrolled and captured in `13_settings.png` and `settings_scroll_1.png` … `settings_scroll_6.png`.

| Section | Rows (source/capture) | Sub-screen status |
|---|---|---|
| Protection | DNS Server, DNS response type, Lightweight Mode, ML Domain Classifier, Auto-reconnect, SafeSearch, YouTube Restricted Mode | DNS Server captured; DNS response dialog captured; ML captured; other option dialogs source-only |
| Advanced & Proxy | HTTPS Filtering (BETA), Proxy & VPN, Tailscale, Root Proxy Mode, Automation Intent Control | Rows captured; all sub-screens source-only |
| Applications | App Management, Trusted networks, Exclude LAN Traffic | Rows captured; screens source-only; Exclude LAN is a toggle |
| Filters | Filter Setup, Enable auto-update, Update frequency, Wi-Fi only, Update notifications, Build Mode, GeoIP Database | Rows captured; Build Mode / Frequency / Notification dialogs source-only or partial |
| Interface | Theme & Colors, Navigation, Language | All three captured (`35_appearance_theme.png`, `36_appearance_navigation.png`, `37_appearance_language.png`) |
| Notifications | Daily summary, Milestone notifications, Home screen tips | Rows captured; toggles in source |
| Privacy & Diagnostics | Hide from Recent Apps, Anonymous Crash Reporting, Local Debug Logging, Export Local Logs | Rows captured; actions source-only |
| Data | Export, Import, Auto-delete old logs, Clear logs, Reset settings | Rows captured; dialogs source-only |
| About | Check for updates, Update channel, About, Sponsor Us | Rows captured; About/update flows source-only |
| Community | Reddit, Telegram Channel, Telegram | Rows captured; external links source-only |
| Footer | `BlockAds v8.4.0` | Captured |

Detailed subscreens:

| ID | Screen / dialog | Observed | Source details / gaps |
|---|---|---|---|
| T1 | DNS Server | Active card (`Plain UDP`, `System Default`, `0.0.0.0`, fallback `9.9.9.9`), Check DNS Leak, Ping All DNS, Fastest DNS, Built-in/Custom tabs, Sort: Fastest, chips All/Standard/Privacy-focused, server list; `33_dns_server.png` | Full provider catalog, custom DNS sheet, fallback DNS sheet, DNS leak bottom sheet, ping results not captured |
| T2 | DNS response type | Dialog: NXDOMAIN, REFUSED, Custom IP (0.0.0.0), Cancel; `34_dns_response_dialog.png` | Verified |
| T3 | Theme & Colors | Theme options System, Light, Dark, OLED; accent swatches; Dynamic (Material You) switch; `35_appearance_theme.png` | Source presets: green, blue, purple, orange, pink, teal, grey; custom color picker; dynamic system color |
| T4 | Navigation | Show labels, Capsule navigation style, Reduce motion; Secondary navigation tab Auto (Default); Navigation position Left; `36_appearance_navigation.png` | Source values: secondary Auto/Filter/VPN; position Left/Right/Bottom |
| T5 | Language | System plus language list with flags; `37_appearance_language.png` shows System, English, Arabic, Czech, German, Spanish, French, Hungarian, Indonesian, Italian, Hebrew and more below | Build currently ships `en` and `vi` only (`localeFilters` in `app/build.gradle.kts`); other language names appear in the list but are not shipped translations in this build |
| T6 | HTTPS Filtering suite | Row captured; screens not captured | `HttpsFilteringScreen`, `HttpsFilteringSettingsScreen`, `HttpsSkippedDomainsScreen`, `HttpsDebugLogsScreen`, `CertInstallationWizardScreen`; certificate install/verification is Android-specific |
| T7 | Proxy & VPN suite | Row captured; screens not captured | `ProxyVpnScreen`, `WireGuardImportScreen`, `WireGuardEditScreen`, `ProxyEditScreen`, `VpnCatalogScreen` (public VPN gate list), `ProtonVpnScreen` (login/2FA), `VpnSettingsScreen`; Tor/Orbot, Shadowsocks and custom proxy options are in source |
| T8 | Tailscale | Row captured; screen not captured | `TailscaleScreen`: status, peers, exit node, settings sheet, peer detail sheet, Taildrop card |
| T9 | Root Proxy Mode | Row captured; screen/dialog not captured | Android root/iptables feature; no direct Windows equivalent |
| T10 | Automation Intent Control | Row captured; dialog not captured | Tasker/automation toggle, bearer token, regenerate token, security dialog; Android broadcasts only |
| T11 | App Management | Row captured; screen not captured | Per-app usage/privacy reports, refresh usage stats; relies on Android usage stats/package permissions |
| T12 | Trusted networks | Row captured; screen not captured | Wi-Fi SSID based auto-pause; Android location/Wi-Fi permissions |
| T13 | GeoIP Database | Row captured; screen not captured | Download/update GeoIP data; used by Statistics destinations |
| T14 | Export / Import / encrypted backup | Rows captured; dialogs not captured | JSON backup, optional passphrase encryption (`EncryptedBackupDialog`); format compatibility must be reviewed before claiming Android backup import |
| T15 | Log retention / clear logs / reset | Rows and clear/retention icons captured; dialogs source-only | Log retention 1/3/7 days or off; confirm clear; reset settings confirm |
| T16 | Update channel / update check / update dialog | Rows captured | Source channels Stable/Beta/Nightly; GitHub APK updater or Play in-app update; Windows needs its own release path |
| T17 | About / Sponsor Us / Community links | Rows captured; screens not captured | About screen source-only; external links use default browser |

## 10. ML Domain Classifier

| ID | Feature | Observed | Source details / gaps |
|---|---|---|---|
| M1 | Header card and metrics | “On-device domain classifier”, Enabled, copy, 292 Evaluated, 132 Blocked, 1214.3 us Avg latency; `27_ml_classifier.png` | Pure local lexical scorer; no cloud lookup. Values are observed debug-emulator metrics, not Windows defaults |
| M2 | Enable switch | On in capture | Source persists `enabled` and syncs classifier config |
| M3 | Pause chips | 15 min, 1 hour, 24 hours; Paused state shows timestamp and Resume; `28_ml_paused.png` | Resume returns to Enabled; pause is time-based and ignores ML rules while custom rules still apply |
| M4 | Exceptions | Empty state “No exceptions yet.”, Add exception, validation dialog; `29_ml_add_exception.png`, test `example.com` added in `31_ml_exception_added.png` | Source sanitizes input, rejects invalid/duplicate, exceptions bypass domain and subdomains, removes matching dynamic rules |
| M5 | Dynamic rules | 11 observed sample rules with category/score; row actions Allow and Remove; Clear all; `32_ml_dynamic_rules.png` | Source caps at 2048 rules, evicts oldest in batches, keeps max 100 in snapshot; Clear all has Undo in simulation/source behavior |
| M6 | Stats reset / empty | Not captured | Fresh Windows start must show 0 metrics and empty lists until real queries occur |

## 11. In-app Browser and external links

| ID | Feature | Observed | Source details / gaps |
|---|---|---|---|
| B1 | Browser page and chrome | Real Android WebView loaded `m.youtube.com`; bottom toolbar Home, Site Info with `m.youtube.com`, Shield badge 2, Floating video, Menu; `21_browser.png` | Source has real WebView, address/search suggestions, navigation history, reload, desktop mode, ad-block/pop-up/shortcut toggles, element picker, element rules, download handling, media playback/PiP |
| B2 | Site Info / Shield / Floating video / Menu | Not captured | Source components: `BrowserBentoMenuSheet`, `SearchSuggestionSheet`, browser rules, element picker; behavior not verified in capture |
| B3 | External test page | System WebView Browser Tester opened `https://adblock.turtlecute.org/`; `20_test_ad_blocking.png` | External app/site; availability outside app |
| B4 | Telegram, Sponsor, Reddit, Telegram Channel links | Not opened | External destinations are known; do not open during automated tests without user intent |

## 12. Android-only surfaces and integrations

These are part of the Android product but do not have a one-to-one Windows screen:

- Home screen widget (`AdBlockWidgetProvider`, `WidgetToggleReceiver`).
- Quick Settings tile (`AdBlockTileService`).
- Boot receiver, foreground VPN service, persistent notification, foreground media playback service.
- Android `VpnService` TUN interface and per-app VPN exclusion (`addDisallowedApplication`).
- Root proxy mode via `iptables`/libsu.
- Android runtime permission dialogs for VPN consent, notification, battery optimization, location for Wi-Fi SSID, usage stats, install unknown APKs.
- Open With / Share import (`.conf`, `.txt`) and app shortcuts.
- Tasker/automation broadcast receiver.

## 13. Permissions and Android-to-Windows mapping

| Android permission / capability | Purpose | Windows equivalent | Plan status |
|---|---|---|---|
| `INTERNET`, `ACCESS_NETWORK_STATE` | Filter downloads, DNS lookups, update checks, browser | Normal desktop network access | Direct |
| `ACCESS_WIFI_STATE`, `ACCESS_FINE_LOCATION`, `ACCESS_COARSE_LOCATION` | Read connected Wi-Fi SSID for Trusted Networks | Wi-Fi network info; location permission can be required on Windows 11 for SSID; manual network allowlist as fallback | Partial / needs validation |
| `FOREGROUND_SERVICE`, `FOREGROUND_SERVICE_SPECIAL_USE`, `WAKE_LOCK` | Keep VPN/filter running and show ongoing notification | Windows service, tray icon, optional startup task | New |
| `POST_NOTIFICATIONS` | Foreground service and app notifications | Windows toast notifications; managed in Windows settings | New, no runtime prompt |
| `RECEIVE_BOOT_COMPLETED` | Auto-reconnect on boot | Windows service startup / startup task, opt-in | New |
| `QUERY_ALL_PACKAGES` | Firewall and Domain Rules app lists | Enumerate installed Win32/MSIX apps; per-app network attribution differs | Partial |
| `PACKAGE_USAGE_STATS` | App Management usage reports | Windows has no equivalent public per-app DNS usage API; may use ETW/WFP events with admin, else limited | Partial / likely gap |
| `REQUEST_IGNORE_BATTERY_OPTIMIZATIONS` | Background reliability | Not applicable; Windows power/startup settings | Android-only |
| `WRITE_EXTERNAL_STORAGE` (API ≤ 28) | Older export path | Windows file picker, no broad storage permission | Direct |
| `BIND_VPN_SERVICE` / `VpnService.prepare` | System-wide local VPN | No Android-style app consent. Options: Windows service + DNS proxy and system DNS change (admin/UAC), optional WFP, or Wintun-based tunnel | New; key design decision |
| `REQUEST_INSTALL_PACKAGES` (github flavor) | In-app APK update | Signed installer/MSIX or manual download; no silent unsigned install | New |
| Root (`su`) | Root proxy mode / iptables | Not available on standard Windows; administrator service + WFP is the closest approved design | Android-only |

## 14. Visual design evidence

Source tokens are authoritative where the screenshot approximation differs.

### Colors (from `ui/theme/Color.kt` and `Theme.kt`)

| Token | Light | Dark | OLED |
|---|---|---|---|
| Background | `#F6F8FA` | `#0D1117` | `#000000` |
| Surface | `#FFFFFF` | `#161B22` | `#000000` |
| Surface variant | `#EFF2F5` | `#21262D` | `#121212` |
| Primary | `#238636` | `#39D353` | `#39D353` |
| On primary | `#FFFFFF` | `#000000` | `#000000` |
| Primary container | `#39D353` | `#238636` | `#238636` |
| Secondary / blue | `#1A73E8` / `#388BFD` | `#58A6FF` | `#58A6FF` |
| Error | `#DA3633` | `#FF6B6B` | `#FF6B6B` |
| Text primary | `#1F2328` | `#F0F6FC` | `#F0F6FC` |
| Text secondary | `#656D76` | `#8B949E` | `#8B949E` |
| Outline | `#656D76` | `#6E7681` | `#2E2E2E` |

Accent presets (source): green `#39D353` / dim `#238636`; blue `#4285F4` / dim `#1A73E8`; purple `#A855F7` / dim `#7C3AED`; orange `#F97316` / dim `#EA580C`; pink `#EC4899` / dim `#DB2777`; teal `#14B8A6` / dim `#0D9488`; grey `#BDBDBD` / dim `#9E9E9E`. Also custom color and Dynamic (Material You) on Android 12+.

### Typography (from `ui/theme/Type.kt`, Android `sp`)

| Style | Size / line height | Weight |
|---|---|---|
| displayLarge / Medium / Small | 57/64, 45/52, 36/44 | Bold |
| headlineLarge / Medium / Small | 32/40 Bold; 28/36, 24/32 SemiBold | Bold / SemiBold |
| titleLarge / Medium / Small | 22/28, 16/24, 14/20 | SemiBold / SemiBold / Medium |
| bodyLarge / Medium / Small | 16/24, 14/20, 12/16 | Normal |
| labelLarge / Medium / Small | 14/20, 12/16, 11/16 | Medium |

Font family in source: `FontFamily.SansSerif` (Roboto on Android).

### Shape, spacing, iconography

- Material 3 components: rounded 14–20 dp cards, pill chips, 12–18 dp buttons, 24 dp dialogs, 26 dp bottom-sheet top corners, 56 dp top app bars, 48 dp touch targets.
- Captured screenshots show roughly 16–20 dp screen padding, white/tonal cards on a very light gray background, green primary actions, blue accent for DNS/security actions, red for blocking/destructive actions, and color-coded icon tiles in Settings.
- Source vector drawables in `app/src/main/res/drawable/` provide most product icons. Material icons are used for common actions in source.
- Launcher/brand icon: green shield with check mark on black (`fastlane/metadata/android/en-US/images/icon.png`; adaptive icon in `res/mipmap-*`).
- Theme cross-fade animation exists in source (`ThemeCrossFade.kt`); reduced motion is a user setting.

### States observed vs missing

- **Observed:** empty Domain Rules tabs and ML exceptions; Add Domain validation error; ML enabled/paused; Firewall off/on; Home connecting/protected; onboarding permission-granted visual; DNS response dialog; theme/navigation/language screens.
- **Not observed:** app splash; loading skeletons; filter download/update progress and failure; DNS ping/benchmark/leak results; update check results; import/export success/failure; offline/network errors; Firewall runtime prompt; Port Rules; saved Domain Rules list; browser sheets and error page; wide two-pane screenshots (source-only behavior).

## 15. Source-only screens list (complete route inventory)

From `NavigationKey.kt` and `HomeApp.kt`: `SplashKey`, `OnboardingKey`, `HomeAppKey`, `HomeKey`, `FilterKey`, `FireWallKey`, `PortRulesKey`, `DnsProviderKey`, `SettingsKey`, `StatisticsKey`, `LogsKey`, `FilterDetailKey`, `FilterOverlapKey`, `AboutKey`, `AppManagementKey`, `TrustedNetworksKey`, `AppearanceThemeKey`, `AppearanceNavigationKey`, `AppearanceLanguageKey`, `DomainRulesKey`, `WireGuardImportKey`, `ProxyVpnKey`, `VpnCatalogKey`, `ProtonVpnKey`, `WireGuardEditKey`, `ProxyEditKey`, `HttpsFilteringKey`, `HttpsDebugLogsKey`, `HttpsSettingsKey`, `HttpsSkippedDomainsKey`, `BrowserKey`, `ElementRulesKey`, `CertInstallationWizardKey`, `GeoIpKey`, `MlClassifierKey`, `VpnSettingsKey`, `TailscaleKey`.

This list, plus the screens and dialogs in sections 2–11, is the baseline for the Windows port. Items marked source-only or not reached need direct verification on Windows and must be reported as gaps until tested.
