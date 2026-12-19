# BlockAds 8.4.0 — Screen and Feature Inventory

Reference device: Android emulator `sle-test` (Pixel 5 profile, Android 14 / API 34, 1080×2340, x86_64 debug build, package `app.pwhs.blockads`).

All screenshots are in [`screenshots/`](screenshots/). Steps below assume the current 5-tab layout: **Home · Filter · Firewall · Domain Rules · Settings** (bottom navigation), with Home's toolbar at the top.

## 1. Launch, Onboarding and Permissions

| Screen / state | How to reach it | What was observed | Screenshot |
|---|---|---|---|
| Launch / splash | Launch app with fresh data (`adb shell monkey -p app.pwhs.blockads ...`) | App opens on onboarding page 1. No separate splash was captured. | `onboarding_1.png` |
| Onboarding 1 — Block Ads Smartly | First launch | Title "Block Ads Smartly", introduction and feature copy; pager dots 1/7; Next. | `onboarding_1.png` |
| Onboarding 2 — Choose DNS Server | Tap Next | DNS choices: System Default (selected, "Recommended", "Use your network's default DNS servers"), AdGuard DNS, Cloudflare DNS, Google DNS (more list rows continue below); Skip; Next; 2/7. | `onboarding_2.png` |
| Onboarding 3 — VPN Permission Required | Tap Next | Key icon, local-VPN explanation, status "✓ Permission granted" (already granted on emulator), 3/7. | `onboarding_3.png` |
| Onboarding 4 — Stay Informed | Tap Next | Notification explanation; blue "Allow Notifications" button; 4/7. | `onboarding_4.png` |
| Onboarding 5 — Keep Protection Running | Tap Next | Battery optimization explanation; green "Disable Battery Optimization" button; 5/7. | `onboarding_5.png` |
| Onboarding 6 — Help Improve BlockAds | Tap Next | Opt-in crash-reporting copy; "Yes, help improve BlockAds" and "No, thanks"; 6/7. | `onboarding_6.png` |
| Onboarding 7 — You're Now Protected! | Tap Next | Green "You're Now Protected!", "Tap \"Get Started\" to enable protection", Get Started button, 7/7. | `onboarding_7.png` |
| Notification permission dialog | Finish onboarding → Home → tap VPN shield to enable protection | Android dialog: "Allow BlockAds to send you notifications?" (system permission). | `03_after_toggle.png` |
| Home — unprotected | Skip onboarding or before enabling VPN | Home shows protection off; VPN control in centre; stats cards still visible. | `02_home.png` |
| Home — protected | Allow notifications after toggling VPN (or enable VPN) | "Protected", "Your device is protected from ads"; circle control with Local VPN, DNS and Firewall badges; notification/foreground service running (`AdBlockVpnService`). | `04_home_protected.png` |

Not reached: Android VPN consent dialog itself (permission was already granted on this emulator before capture; onboarding showed "Permission granted").

## 2. Home and Toolbar

How to reach: tap **Home** in the bottom navigation.

- **Home content**: protection status, central circular VPN toggle, pills/badges (`Local VPN`, `DNS`, optional `Firewall` when firewall is enabled), Total Queries, Blocked, Block Rate, Filter Rules, Downloaded/Uploaded, daily progress and dismissible tip card (`Tip 1/2 — Background Activity`, buttons `Dismiss` / `Allow`). Tip 1/2 was dismissed during the session.
- **Top toolbar (left to right)**:
  - **Test Ad Blocking** (ad-block icon): opens an external browser intent; on the emulator this opened the system "WebView Browser Tester" to `https://adblock.turtlecute.org/` instead of an in-app screen (`20_test_ad_blocking.png`). External site availability is outside the app.
  - **Telegram** (paper-plane icon): external link; not opened to avoid leaving the app/sending anything.
  - **Browser** (globe icon): opens the in-app browser (`21_browser.png`).
  - **Statistics** (bar-chart icon): opens Statistics (`22_statistics.png`).
  - **Logs** (document icon): opens Logs (`24_logs.png`).
  - **Edit** (pencil icon): enters dashboard edit mode with red **Remove** badges on widgets and **OK** (`26_dashboard_edit.png`).

### Statistics

How to reach: Home → Statistics toolbar icon (or back from logs/stats).

- Overview cards: All Time Queries `285`, All Time Blocked `229`, Today Queries `285`, Today Blocked `229`.
- Block Rate card: `80.4%`.
- Activity Charts with four range tabs: `24 Hours`, `7 Days`, `4 Weeks`, `12 Months`, plus chart and `Zoom Out` / `Zoom In` when scrolled (`22_statistics.png`, `23_statistics_scroll.png`).
- Traffic Destinations: `12 queries`; observed rows Russia `10 (83.3%)`, China `2 (16.7%)`.
- Reasons for Blocking: header `243 blocked`; description "The Security, Privacy and/or Parental Control settings that blocked the most queries." Category rows were below the captured fold.
- Captured values were produced by opening `m.youtube.com` in the in-app browser during the session.

### Logs

How to reach: Home → Logs toolbar icon.

- Segmented filter: `All`, `Blocked`, `Allowed`.
- Dropdown chips: `All Time`, `All Apps`.
- Request cards show IP address/domain (`34.8.226.60`, `2a02:6b8:a::a:443`, etc.), app (`Unknown`, `WebView Shell`), time (`12:03:10`), protocol (`UDP`, `HTTPS`, `TCP`, `A`), `http3` chip where shown, status (`Allowed`/`Blocked`) and a per-row action (`Block`/`Unblock`). (`24_logs.png`)
- Tapping a row opens a bottom sheet (`25_log_detail.png`): value/status, `Query Type`, `Response Time` (`N/A`), `Time`, `App`, `Resolved IP`, `Blocked By` (`connection`), and action `Block this domain` (second action was below the fold).

### Home edit mode

How to reach: Home → pencil toolbar icon.

- Shows "Edit", red **Remove** buttons above Total Queries/Blocked, Block Rate/Filter Rules and traffic widgets, and **OK** at top right (`26_dashboard_edit.png`). Tapping Remove hides that widget; OK leaves edit mode.

## 3. Filter

How to reach: bottom navigation → **Filter**.

| Screen / state | How to reach it | What was observed | Screenshot |
|---|---|---|---|
| Filter Setup list | Filter tab | Title "Filter Setup"; search icon; chips `All`, `Starred`, `Ad Blocking`; five built-in cards: EasyPrivacy, StevenBlack Unified, 1Hosts (Lite), ABPVN, ABPVN List; each shows description, rule count, last update (`19/12 11:56`), source URL and a Star button. | `05_filter.png` |
| Filter detail — EasyPrivacy | Tap EasyPrivacy card | Title EasyPrivacy; `Enabled` status/toggle; description; `Built-in`; `51.7K Rules`; `19/12 11:56 Last updated`; source URL; `Update` button; Rule Breakdown (`1.7 MB`) with DNS Domains `43.7K`, IP & CIDR `8`, Cosmetic Hiding `2`, CSS Injection `4`, Scriptlets `45`, URL Path Blocks `7.9K`. | `38_filter_detail.png` |

Not captured: Filter search overlay/result state; filter download/update progress/error states (Update was not tapped during exploration).

## 4. Firewall

How to reach: bottom navigation → **Firewall**.

| Screen / state | How to reach it | What was observed | Screenshot |
|---|---|---|---|
| Firewall disabled | Firewall tab, master switch off | Title "Firewall", subtitle "Disabled"; master switch, search icon, overflow menu; "Ask when app connects" toggle card; tabs `User Apps (3)` / `System Apps (34)`; chips `All`, `Blocked (0)`, `Allowed (3)`; user app rows (SleProbe hidden/pkg, SleProbe, Streaming Link Extractor) with package names and switches. | `06_firewall.png` |
| Firewall enabled | Tap master switch at top right of Firewall | Subtitle shows blocked-app count (`0 apps blocked` initially); switch turns green; Firewall badge appears on Home. | `45_firewall_enabled.png`, `46_firewall_on.png` |
| System Apps tab | Tap `System Apps (34)` | Observed rows: Android Services Library, Android System (`com.android.adservices.api`), Android System WebView, Bluetooth, Calendar, Calendar Storage (list continues); Allowed count 34. | `44_firewall_system_apps.png` |
| App config sheet | Tap an app row (e.g. SleProbe) | Bottom sheet with app icon/name/package, open-in-app-info icon, "Configure Rule": `Block Wi-Fi` (red toggle on), `Block Mobile Data` (red toggle on), `Schedule` ("Block only during specific hours", switch). Sheet continues below the fold. | `07_firewall_app_dialog.png` |
| Search mode | Tap search icon | Search field `Search apps…` appears above the prompt card. | `45_firewall_enabled.png` |

Not captured: Firewall overflow menu items (Port Rules, Refresh apps, enable all user/system apps — visible in source `FirewallTopBar.kt`), firewall "Ask when app connects" runtime prompt sheet, Port Rules screen, lower part of the app config sheet (Save/Delete), and the full 34 system-app list.

## 5. Domain Rules

How to reach: bottom navigation → **Domain Rules**.

| Screen / state | How to reach it | What was observed | Screenshot |
|---|---|---|---|
| Whitelist (empty) | Domain Rules tab | Title "Domain Rules", `0 rules`; toolbar icons Quick Rule Presets, Reorder priority, Rule Guide, Import; tabs Whitelist / Blocklist / SNI Proxy; search field `e.g. example.com`; empty state "No whitelisted domains"; `Add Domain` FAB. | `08_domain_rules.png` |
| Blocklist (empty) | Tap Blocklist tab | Empty state "No blocklisted domains". | `11_domain_blocklist.png` |
| SNI Proxy (empty) | Tap SNI Proxy tab | Card "SNI Proxy Routing", description, `Add YouTube Preset` button; `0 rules`. | `12_sni_proxy.png` |
| Add Domain form | Tap `Add Domain` FAB | Cancel/Save; Filter Rule; Type dropdown (`HOST-SUFFIX`, hint "Matches the domain and all of its subdomains."); Param field; Policy chips `REJECT`, `REJECT-DROP`, `DIRECT`, `PASS`, `PASS-RULE`, `PROXY`; selected policy description; Target App `All apps (Global)`; live `RULE PREVIEW` (`HOST-SUFFIX,<param>,DIRECT`). | `09_add_domain.png` |
| Add Domain validation | Tap Save with empty Param | Save did not create a rule; the Param field showed the error state (UI tree exposed no inline error text; visually a red border, possibly a toast). | `10_add_domain_validation.png` |
| Quick Rule Presets | Tap toolbar icon Quick Rule Presets | Bottom sheet "Quick Rule Presets — Select one or more preset packs to add at once": Block QUIC (UDP 443), Block STUN / WebRTC, Block DoT (Port 853), Block Loopback Access, Block DoH / DNS Bypass, Block Telemetry & Analytics, Block Social Trackers, with rule syntax; footer button `Add 0 rules`. | `39_rule_presets.png` |
| Rule Guide | Tap toolbar icon Rule Guide | Sheet "Rule Types & Syntax Guide"; Cancel; search field `Search filters…`; category chips `All (43)`, `Domain`, `IP & Network`, `App & Process`; rule cards with description, Example, Matches, and best-use note (HOST-SUFFIX, HOST, etc.). | `40_rule_guide.png` |
| Import | Tap toolbar icon Import | Bottom sheet "Import — Import allowed or blocked domains from hosts file, Adblock syntax, or plain text"; `Whitelist` / `Blocklist` selector; `Import from File`, `Paste from clipboard`; text box `Domain (e.g. example.com)`; `Import` button. | `41_rule_import.png` |

Not captured: Reorder priority sheet, Type dropdown options, Target App picker, SNI `Add YouTube Preset` result, saved-rule list (no rule was saved on the emulator), and import confirmation/error states. A test Add Domain entry was cancelled.

## 6. Settings

How to reach: bottom navigation → **Settings**. Sections observed while scrolling (`13_settings.png`, `settings_scroll_1.png` … `settings_scroll_6.png`):

- **Protection**: DNS Server (`System Default`), DNS response type (`Custom IP (0.0.0.0)`), Lightweight Mode, ML Domain Classifier, Auto-reconnect, SafeSearch, YouTube Restricted Mode.
- **Advanced & Proxy**: HTTPS Filtering (BETA), Proxy & VPN, Tailscale, Root Proxy Mode, Automation Intent Control (`Disabled`).
- **Applications**: App Management, Trusted networks, Exclude LAN Traffic.
- **Filters**: Enable auto-update, Update frequency (`Every 24 hours`), Wi-Fi only, Update notifications (`Silent`), Build Mode (`Built via server`), GeoIP Database.
- **Interface**: Theme & Colors, Navigation, Language.
- **Notifications**: Daily summary, Milestone notifications, Home screen tips.
- **Privacy & Diagnostics**: Hide from Recent Apps, Anonymous Crash Reporting, Local Debug Logging, Export Local Logs.
- **Data**: Export, Import, Auto-delete old logs (`After 7 days`).
- **About**: Check for updates, Update channel (`Stable`), About (`BlockAds v8.4.0`), Sponsor Us.
- **Community**: Reddit, Telegram Channel, Telegram.
- Footer: `BlockAds v8.4.0`.

### Settings sub-screens inspected

| Screen / dialog | How to reach | What was observed | Screenshot |
|---|---|---|---|
| DNS Server | Settings → DNS Server | Active DNS Server card (`Plain UDP`, `System Default`, `0.0.0.0`, Fallback DNS `9.9.9.9`); `Check DNS Leak`, `Ping All DNS`, `Fastest DNS`; Built-in / Custom tabs; `Sort: Fastest`; chips All / Standard / Privacy-focused; server list System Default (Plain), AdGuard DNS (DoH), AdGuard DNS (DoQ), AdGuard (DNS Stamp), more below. | `33_dns_server.png` |
| DNS response type dialog | Settings → DNS response type | Options `NXDOMAIN` ("Domain does not exist (standard)"), `REFUSED` ("Query refused (better compatibility)"), `Custom IP (0.0.0.0)` ("Return a null route address (default)"), Cancel. | `34_dns_response_dialog.png` |
| Theme & Colors | Settings → Interface → Theme & Colors | Theme options `System`, `Light`, `Dark`, `OLED`; Accent Color swatches; `Dynamic (Material You)` card with switch. | `35_appearance_theme.png` |
| Navigation | Settings → Interface → Navigation | Switches `Show Bottom Navigation Labels`, `Capsule Navigation Style`, `Reduce Motion`; `Secondary Navigation Tab` = `Auto (Default)`; `Navigation Position` = `Left`. | `36_appearance_navigation.png` |
| Language | Settings → Interface → Language | Selectable list with flags: System, English, العربية, Čeština, Deutsch, Español, Français, Magyar, Bahasa Indonesia, Italiano, עברית (more below). | `37_appearance_language.png` |
| ML Domain Classifier | Settings → ML Domain Classifier | See below. | `27_ml_classifier.png` |

Not captured: HTTPS Filtering, Proxy & VPN, Tailscale, Root Proxy Mode, Automation Intent Control, App Management, Trusted networks, GeoIP Database, Filter search, Data Export/Import dialogs, Check for updates, About/Sponsor/Reddit/Telegram external links, and the option dialogs for Update frequency / notifications / auto-delete / channel.

### ML Domain Classifier

How to reach: Settings → Protection → ML Domain Classifier. (The screen is closed with the back/Close button.)

- Header card: `On-device domain classifier`, status `Enabled` (or `Paused`), copy "Runs in the DNS filter path with no cloud lookup. Target latency is under 0.02 ms.", metrics `292 Evaluated`, `132 Blocked`, `1214.3 us Avg latency` (observed on debug x86_64 emulator).
- `Enable ML classifier` switch; `Temporarily ignore ML rules` card with chips `15 min`, `1 hour`, `24 hours` and a `Resume` chip while paused.
- Paused state (`28_ml_paused.png`): status `Paused`, line `Paused until 12/19/26 12:20 PM`, chips plus `Resume`. Resume returned the status to `Enabled`.
- `Exceptions`: copy "These domains and their subdomains bypass ML classifier rules."; empty state `No exceptions yet.`; `Add exception` button opens dialog `Add ML exception` with `example.com` placeholder and `Add`/`Cancel` (`29_ml_add_exception.png`).
- Test exception `example.com` was added with test data (`31_ml_exception_added.png`); it was left in emulator app data.
- `Dynamic rules`: copy "Created in real time when the classifier blocks a domain."; list observed after browsing: `notes-analytics-events.apple.com` (Telemetry - score 50), `api-adservices.apple.com` (Advertising - score 55), `weather-analytics-events.apple.com` (Telemetry - score 50), `metrics.mzstatic.com` (Telemetry - score 45), `metrics.icloud.com` (Telemetry - score 45), `analytics-api.samsunghealthcn.com`, `metrics2.data.hicloud.com`, `data.ads.oppomobile.com`, `metrics.data.hicloud.com`, `ck.ads.oppomobile.com`, `adx.ads.oppomobile.com`; each row has `Allow` and `Remove`, plus `Clear all` (`32_ml_dynamic_rules.png`).

## 7. In-app Browser and External Links

| Screen | How to reach | What was observed | Screenshot |
|---|---|---|---|
| In-app Browser | Home → globe icon | Full-screen Browser activity loaded `m.youtube.com`; bottom toolbar: `Home`, `Site Info` + `m.youtube.com`, `Shield` badge `2`, `Floating video`, `Menu`. | `21_browser.png` |
| Test Ad Blocking external page | Home → ad-block icon | Left the app to system WebView Browser Tester at `https://adblock.turtlecute.org/`. | `20_test_ad_blocking.png` |

Not captured: browser Site Info, Shield sheet, Floating video, browser menu, page load errors/offline states.

## 8. States and Data Notes

- Empty states captured: Domain Rules whitelist, blocklist, SNI list; ML exceptions.
- Permission state captured: notification permission prompt; onboarding VPN permission shown as already granted.
- Validation captured: Add Domain Save with empty Param (no rule created; field error).
- Loading/skeleton states were not captured; filter lists finished loading before most captures (no spinner captured). Error states for downloads, update checks, DNS tests, and firewall prompts were not reached.
- Test data used: only emulator test apps (`SleProbe`, `Streaming Link Extractor`), sample domains (`example.com`, `ads.example.com` cancelled), and local session traffic from `m.youtube.com`. No real personal accounts, purchases, messages, or production data were used.
- Session side effects (safe/test only): VPN protected state, Firewall master switch left ON, ML classifier test exception `example.com`, filter lists auto-updated by the app, sample query/log counters from opening `m.youtube.com`.
