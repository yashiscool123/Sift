# Test Checklist — Observed Features vs Simulation

Status legend:
- **Simulated** — visible in the simulation and interactive locally.
- **Partial** — key UI/state reproduced; behavior or secondary parts mocked/limited.
- **Placeholder** — row/button exists but the Android screen was not captured; simulation shows a labelled placeholder dialog.
- **Not simulated** — observed on the emulator but absent from the simulation.

| # | Area / feature (observed on emulator) | Simulation status | Notes / test steps in simulation |
|---|---|---|---|
| 1 | Seven onboarding pages, pager dots, Next/Skip | Simulated | Show onboarding → step through 7 pages; Get Started → Home (unprotected). Page 1 copy/layout approximated. |
| 2 | Onboarding DNS selection | Simulated | Page 2: select System Default / AdGuard / Cloudflare / Google; choice stored. |
| 3 | Onboarding VPN permission granted state | Simulated (visual) | Shows "✓ Permission granted" with simulated note; no Android consent. |
| 4 | Onboarding notifications / battery / crash opt-in | Simulated (visual) | Buttons change local state; labelled simulated. |
| 5 | Home unprotected / protected states and shield toggle | Simulated | Home → tap orb → simulated permission dialog → Allow = protected. Turning off works. |
| 6 | Home Local VPN / DNS / Firewall badges | Simulated | Firewall badge appears when Firewall master switch is on. |
| 7 | Home stats cards, block rate, filter rules, traffic, tip card | Simulated | Sample values; Dismiss/Allow removes tip; widgets can be removed in Edit mode. |
| 8 | Home dashboard Edit mode (Remove badges, OK) | Simulated | Home → pencil → Remove hides widgets → OK. Reset via desktop panel restores. |
| 9 | Home top toolbar: Test Ad Blocking | Partial (placeholder) | Shows labelled dialog: external URL opens in external browser on Android. |
| 10 | Home top toolbar: Telegram link | Partial (placeholder) | Labelled external-link dialog. |
| 11 | Statistics overview, block rate, range tabs, chart | Simulated | Ranges change chart; values sample data. |
| 12 | Statistics Traffic Destinations & Reasons for Blocking | Simulated | Observed Russia/China rows; reason category breakdown is labelled sample. Zoom buttons display-only. |
| 13 | Logs All/Blocked/Allowed, All Time, All Apps filters | Simulated | Segmented/chips filter the sample rows (All Apps cycles). |
| 14 | Log entries and per-row Block/Unblock | Simulated | Toggles local sample status; no real firewall change. |
| 15 | Log detail bottom sheet + action | Simulated | Tap row → detail sheet; Block/Allow toggles local row. |
| 16 | Filter Setup list: 5 built-in filters, chips, Star | Simulated | Star toggles Starred chip; chips filter; 5 cards match observed list. |
| 17 | Filter detail (EasyPrivacy layout, counts, breakdown) | Simulated | Tap EasyPrivacy; Enable toggle, Update button (mocked), breakdown. Other filters use sample counts. |
| 18 | Filter search | Partial | Shows labelled placeholder dialog; overlay was not captured. |
| 19 | Firewall master switch, Disabled/enabled subtitle, badge | Simulated | Toggle changes subtitle and Home badge. |
| 20 | Firewall "Ask when app connects" toggle | Simulated (setting only) | Switch works; Android runtime permission prompt not triggered. |
| 21 | Firewall search field | Simulated | Search icon shows field; filters apps live. |
| 22 | Firewall User Apps / System Apps tabs and All/Blocked/Allowed chips | Simulated | User 3 apps; System shows 6 of 34 observed sample rows. |
| 23 | Firewall app row switch and app config sheet | Simulated | Toggle/block works; sheet has Block Wi-Fi, Block Mobile Data (red), Schedule, Done, Delete rule; counts update. External app-info is a toast. |
| 24 | Firewall overflow menu (Port Rules, Refresh, enable all user/system) | Partial | Menu and local bulk actions simulated; Port Rules opens a labelled placeholder. |
| 25 | Domain Rules Whitelist/Blocklist/SNI tabs, search, empty states | Simulated | Tabs and empty states reproduced; search filters rules once added. |
| 26 | Add Domain form, type/policy/target, live preview | Simulated | Policy chips and rule preview update; Type and Target pickers work with representative options. |
| 27 | Add Domain validation (empty Param) | Simulated | Save with empty Param shows red field, inline error and toast; no rule added. |
| 28 | Add Domain save / rule list / delete | Simulated | Saves to current tab locally; delete removes local rule; no VPN rule applied. |
| 29 | Quick Rule Presets sheet with pack selection and Add N rules | Simulated | All 7 observed packs with syntax; Add adds parsed rules to local Blocklist. |
| 30 | Rule Types & Syntax Guide with search/categories | Partial | Sheet layout, chips, search and HOST-SUFFIX/HOST/etc. reproduced; 7 representative types of 43. |
| 31 | Domain Rule Import sheet | Partial (functional local) | Whitelist/Blocklist selector and text parser work; File picker/clipboard are labelled unavailable. |
| 32 | Reorder priority | Partial (placeholder) | Sheet states order editing is not interactive; empty state when no rules. |
| 33 | SNI Proxy tab + Add YouTube Preset | Simulated | Adds 3 local SNI rules; no proxy exists. |
| 34 | Settings main list, all sections and rows | Simulated (main list) | All observed sections/rows reproduced with icons, values and switches; values update locally. |
| 35 | Settings sub-rows not captured (HTTPS Filtering, Proxy & VPN, Tailscale, Root Proxy Mode, Automation, App Management, Trusted networks, GeoIP) | Placeholder | Timing/labels match rows; each opens labelled placeholder dialog. |
| 36 | Settings option pickers (Update frequency, notifications, auto-delete, channel, Build Mode) | Partial | Working option sheets with simulated values. |
| 37 | DNS Server screen and selection | Simulated | Built-in list, filters, Built-in/Custom tabs; selection updates active card; leak/ping actions simulated. |
| 38 | DNS response type dialog and value | Simulated | NXDOMAIN / REFUSED / Custom IP (0.0.0.0); updates settings row. |
| 39 | Theme & Colors (System/Light/Dark/OLED, accent, dynamic) | Simulated | Applies live to simulation; Dynamic switch shows simulated note. |
| 40 | Navigation settings (labels, capsule, reduce motion) | Simulated | Toggles apply to bottom navigation and animations; secondary tab/position are sample pickers. |
| 41 | Language list | Partial | Matches observed list/flags; selection stored, UI text remains English with notice. |
| 42 | Notifications / Privacy / Data settings toggles and rows | Simulated/Placeholder | Toggles work in memory; Export/Import/Export Logs and update check placeholders labelled mocked. |
| 43 | About, Sponsor, Reddit, Telegram links | Placeholder | Labelled external-link dialogs. |
| 44 | ML Domain Classifier header, status, metrics, enable switch | Simulated | Status changes Enabled/Disabled; metrics are observed sample values (292, 132, 1214.3 us). |
| 45 | ML pause chips (15 min / 1 hour / 24 hours) and Resume | Simulated | Status Paused, "Paused until …" timestamp, Resume chip restores Enabled. |
| 46 | ML exceptions list, Add exception dialog, validation, Remove | Simulated | Domain validation, duplicate check, add/remove in memory. |
| 47 | ML dynamic rules list, Allow, Remove, Clear all | Simulated | All 11 observed dynamic rules sample; Allow adds to exceptions; Clear all has Undo. |
| 48 | In-app Browser chrome (Site Info, Shield badge, Floating video, Menu) | Partial (visual) | Static mocked YouTube-style page labelled "Mocked page"; toolbar/sheets reproduced; no page load. |
| 49 | Browser Site Info / Shield / Floating video / Menu actions | Simulated/Partial | Sheets and toasts work; external browser/menu placeholder; no real WebView. |
| 50 | Loading/skeleton, filter download/update progress, DNS leak results, update check, network errors | Not simulated | Not captured or not reachable offline; update checks and DNS tests are placeholder/simulated messages. |
| 51 | Android VPN consent, notification permission, battery optimization, file picker, system share sheet, clipboard | Not simulated | Browser cannot call Android system APIs; UI states are simulated or labelled unavailable. |
| 52 | Expanded/tablet two-pane layouts | Not simulated | Simulation is a single portrait phone frame. |
| 53 | Firewall permission prompt when an app connects | Not simulated | Requires a real VPN/firewall connection on Android; not triggered in emulator session. |

## Coverage statement

The simulation reproduces the main observed navigation and most captured screens: onboarding, Home and edit mode, Statistics, Logs and detail, Filter and EasyPrivacy detail, Firewall (list, tabs, search, app sheet, master switch), Domain Rules (tabs, Add Domain, validation, presets, guide, import), Settings (full list plus DNS, theme, navigation, language), ML Domain Classifier (all observed states/actions), and Browser chrome. It does **not** fully cover uncaptured sub-screens, real network/VPN behavior, browser page content, system permission flows, or loading/error states listed above.
