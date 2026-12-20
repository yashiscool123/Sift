# Screen Map and Navigation Flows

**Historical Stage 1 map of the phone app’s screens and flows. Current Windows navigation and features are described in [`README.md`](README.md).**

The map is based on `HomeApp.kt`, `NavigationKey.kt`, `BottomBarScreen.kt`, source screens, screenshots, and the walkthrough. Old stage-1 mapping text below is kept for reference. It is based on `HomeApp.kt`, `NavigationKey.kt`, `BottomBarScreen.kt`, source screens, screenshots, and the walkthrough.

## 1. Top-level flow

```text
App launch
  └─ Splash (startup checks, preferences)
       ├─ first run / onboarding not complete ──> Onboarding (7 pages)
       │                                              └─ Get Started / Skip ──> Main shell (Home)
       └─ otherwise ──────────────────────────────────────────────────────────> Main shell (Home)
```

Onboarding is a linear seven-page flow with Skip on the early pages:

```text
1 Block Ads Smartly
  → 2 Choose DNS Server (System Default / AdGuard / Cloudflare / Google / more)
  → 3 VPN Permission (Android consent)
  → 4 Notifications (Android runtime permission)
  → 5 Battery Optimization (Android system dialog)
  → 6 Help Improve BlockAds (opt-in crash reports)
  → 7 You’re Now Protected! → Get Started → Home (unprotected until protection is enabled)
```

## 2. Main shell

```text
Main shell (5 destinations; second destination is Filter or Proxy)
├── Home
│   ├── toolbar: Test Ad Blocking (external), Telegram (external), Browser, Statistics, Logs, Edit
│   ├── power control → Android VPN consent → connecting → protected
│   ├── routing mode pill → Routing Mode sheet
│   ├── feature chips → DNS / HTTPS Filtering / Tailscale / Firewall / Filter Rules
│   ├── stats widgets → Logs, Statistics, Filter detail, Domain Rules
│   ├── blocked-domain action sheet → whitelist / wildcard / custom block / logs
│   ├── warning banners → update, Private DNS warning, VPN revoked, filter load failed
│   └── milestone sheet, tip card, rate-app prompt
├── Filter (or Proxy)
│   ├── Filter
│   │   ├── Filter Setup list (chips, search, Star, Add filter, catalog, overlap)
│   │   └── Filter detail → enable/disable, Update, breakdown, edit/delete
│   └── Proxy
│       └── Proxy & VPN → WireGuard import/edit, custom proxy edit, VPN catalog,
│           ProtonVPN, VPN settings, Tor connect, subscriptions
├── Firewall
│   ├── master switch, Ask when app connects, search, overflow menu
│   ├── User Apps / System Apps tabs and All / Blocked / Allowed chips
│   ├── App config sheet → Block Wi-Fi, Block Mobile Data, Schedule, Done/Delete
│   ├── Runtime permission prompt (when an app connects without a rule)
│   └── Port Rules → Add port rule dialog
├── Domain Rules
│   ├── Whitelist / Blocklist / SNI Proxy tabs, search, empty/list states
│   ├── Add Domain → type, param, policy, target app, live preview, validation
│   ├── rule row → edit/delete, rule type picker, app multi-picker
│   ├── Quick Rule Presets → select packs → Add N rules
│   ├── Reorder priority
│   ├── Rule Guide → search/category filter/rule cards
│   ├── Import → Whitelist/Blocklist, file, clipboard, text box → Import
│   └── SNI Proxy → Add YouTube Preset / Add Reddit Preset / Add/Edit SNI rule
└── Settings
    ├── Protection → DNS Server, DNS response type, Lightweight Mode,
    │   ML Domain Classifier, Auto-reconnect, SafeSearch, YouTube Restricted Mode
    ├── Advanced & Proxy → HTTPS Filtering (BETA), Proxy & VPN, Tailscale,
    │   Root Proxy Mode, Automation Intent Control
    ├── Applications → App Management, Trusted networks, Exclude LAN Traffic
    ├── Filters → Filter Setup, auto-update, frequency, Wi-Fi only,
    │   notifications, Build Mode, GeoIP Database
    ├── Interface → Theme & Colors, Navigation, Language
    ├── Notifications → Daily summary, Milestone notifications, Home screen tips
    ├── Privacy & Diagnostics → Hide from Recent Apps, Anonymous Crash Reporting,
    │   Local Debug Logging, Export Local Logs
    ├── Data → Export, Import, Auto-delete old logs, Clear logs, Reset settings
    ├── About → Check for updates, Update channel, About, Sponsor Us
    └── Community → Reddit, Telegram Channel, Telegram
```

## 3. Home sub-flows

```text
Home (unprotected)
  → tap power
    → Android VPN consent (only if not already granted)
    → connecting: loading filter lists / establishing VPN
    → Home (protected)
      → tap power → stopping → Home (unprotected)

Home (protected)
  → routing-mode pill → choose VPN / Root Proxy (Android-specific) / configure Proxy & VPN
  → tap feature chip → matching feature screen/tab
  → tap a blocked domain/widget → Blocked domain action sheet
  → toolbar Edit → Remove/Add/Move widgets → OK
  → tip card → Dismiss / Allow (Allow can open battery optimization or relevant feature)
```

Captured path in the recording: Home → Statistics → Logs → Log detail → Filter → Filter detail → Firewall tabs/app sheet → Domain Rules / Presets / Guide / Add Domain → Browser → Home edit → Settings → ML → Theme & Colors → Home.

## 4. Statistics and Logs

```text
Home
  ├── toolbar Statistics → Statistics
  │     ├── overview cards
  │     ├── range tabs: 24 Hours / 7 Days / 4 Weeks / 12 Months
  │     ├── chart with Zoom Out / Zoom In
  │     ├── Traffic Destinations
  │     ├── Reasons for Blocking
  │     ├── filter detail (source)
  │     └── back → Home
  └── toolbar Logs → Logs
        ├── All / Blocked / Allowed
        ├── All Time chip, All Apps chip → app filter sheet (source)
        ├── search / query route parameter (source)
        ├── row → Log detail sheet → Block/Allow this domain
        ├── clear logs / retention / export (source)
        └── back → Home
```

## 5. Filter and Firewall

```text
Filter tab
  → Filter Setup
      → card → Filter detail → Enable toggle, Update, breakdown, edit/delete
      → Star → Starred filter
      → Add filter / catalog / tags / overlap (source)

Firewall tab
  → Firewall root
      → master switch → enabled/disabled + Home badge
      → search → filter app list
      → User Apps / System Apps → All / Blocked / Allowed
      → app row or switch → block/allowed; app row opens config sheet
      → overflow → Port Rules / Refresh apps / enable all / reopen prompts
      → Port Rules → Add port rule dialog (source)
```

## 6. Domain Rules

```text
Domain Rules tab
  ├── Whitelist / Blocklist
  │     ├── search → filter rules
  │     ├── Add Domain → validate → Save (block list) → rule appears
  │     ├── rule row → Edit / Delete
  │     ├── Import → file / clipboard / text → parse → import
  │     └── toolbar → Reorder priority
  ├── Quick Rule Presets → choose packs → Add N rules → Blocklist
  ├── Rule Guide → search/category → rule cards
  └── SNI Proxy
        ├── Add YouTube Preset / Add Reddit Preset
        └── Add/Edit SNI rule → domain list, target apps, proxy target
```

Captured Add Domain path: FAB → form → Save with empty Param → validation error / no rule → Cancel. A real save and saved-rule list were not captured.

## 7. Settings sub-screens

```text
Settings
  ├── Protection
  │     ├── DNS Server
  │     │     ├── Check DNS Leak → leak test sheet
  │     │     ├── Ping All DNS / Fastest DNS
  │     │     ├── Built-in / Custom → select provider
  │     │     ├── Custom DNS sheet / Fallback DNS sheet
  │     │     └── back
  │     ├── DNS response type → dialog
  │     └── ML Domain Classifier
  │           ├── Enable switch
  │           ├── Pause 15 min / 1 hour / 24 hours; Resume
  │           ├── Add exception dialog → validate → add; Remove
  │           └── Dynamic rules → Allow / Remove / Clear all
  ├── Advanced & Proxy
  │     ├── HTTPS Filtering (BETA) → settings, debug logs, skipped domains, cert wizard
  │     ├── Proxy & VPN → profiles, subscription, Tor, VPN catalog, ProtonVPN
  │     ├── Tailscale → status, exit node, peer detail, settings, Taildrop
  │     ├── Root Proxy Mode (Android root)
  │     └── Automation Intent Control → security dialog
  ├── Applications
  │     ├── App Management → per-app reports
  │     └── Trusted networks
  ├── Filters
  │     ├── Filter Setup (when Filter is not in bottom bar)
  │     ├── auto-update / frequency / Wi-Fi only / notifications / Build Mode
  │     └── GeoIP Database
  ├── Interface → Theme & Colors; Navigation; Language
  ├── Notifications → toggles
  ├── Privacy & Diagnostics → toggles and export logs
  ├── Data → Export / Import / log retention / clear logs / reset
  ├── About → updates / channel / About / Sponsor
  └── Community → Reddit / Telegram Channel / Telegram
```

On compact windows, sub-screens replace the Settings list and show a back arrow. On expanded windows, the source keeps a list/detail split (45% / 55%).

## 8. Wide-screen behavior in source

| Surface | Compact (< 600 dp) | Expanded (≥ 600 dp, or landscape ≥ 840 dp) |
|---|---|---|
| Navigation | Bottom navigation bar; optional floating capsule | Left or right navigation rail; optional floating capsule |
| Home | Single scrolling column | Two independently scrolling panes: hero 44%, stats 56% |
| Settings | List → detail screen | List/detail side by side |
| Filter | List → detail screen | List/detail side by side |
| Bottom sheets | Bottom sheets | Bottom sheets on compact; source keeps Material bottom sheets and some dialogs |

## 9. Proposed Windows navigation mapping

| Android interaction | Windows equivalent |
|---|---|
| Bottom tab / rail click | Left mouse click; touch; keyboard shortcuts on rail items |
| Android Back gesture / button | `Alt+Left`, mouse back button, or visible Back button. `Esc` closes sheets/dialogs first. At a non-Home tab root, Back returns to Home, matching source |
| Screen rotation / fold / freeform resize | Live layout reflow at 600 DIP width breakpoint; minimum window size |
| Swipe / pull / long press | Prefer visible buttons or context menus. Do not hide required actions behind mobile-only gestures |
| Android home/app switch | Window minimize; optional close-to-tray is an explicit setting, not default |
| Android share sheet / file picker | Windows file dialogs / “Open with” association; never auto-share |
| Android external intent | Default browser when the user clicks a link; test page can open in-app Browser if preferred |
| Android notification | Windows toast notification, only if enabled |
| Android foreground service | Windows service + tray status; explicit elevation for system DNS/firewall changes |
| Android Quick Settings / widget / Tasker | Out of scope for first release; optional tray toggle and startup task. Evaluate CLI/URI automation only if requested |

## 10. Route completeness status

| Route group | Captured | Source-only / not reached |
|---|---|---|
| Onboarding | 7 pages, notification dialog, permission-granted visual | Splash, real VPN consent, battery dialog, actual crash opt-in runtime |
| Home | Unprotected, protected/connecting, edit, toolbar icons | Loading/error, routing sheet, milestones, warnings, blocked-domain sheet, extra widgets |
| Statistics | Overview, chart, destinations | Reasons rows, filter drill-down, empty states |
| Logs | List, filters, detail sheet | Search, app sheet, clear/retention, export, empty/error |
| Filter | List, EasyPrivacy detail | Search, custom filters, catalog, tags, overlap, update progress/error |
| Firewall | Off/on, tabs, search, app sheet top | Overflow actions, Port Rules, runtime prompt, config sheet bottom, full system list |
| Domain Rules | Tabs, empty states, Add Domain, validation, 7 presets, guide, import | Saved rules, edit/delete, pickers, reorder, remaining presets, SNI dialog, import results |
| Settings | Full list, DNS Server, DNS response, Theme, Navigation, Language, ML | HTTPS Filtering suite, Proxy/VPN suite, Tailscale, App Management, Trusted networks, GeoIP, dialogs, backup, updates |
| Browser | YouTube page and toolbar | Site Info, Shield, Floating video, Menu, element rules, errors/offline |
| External | Test Ad Blocking page | Telegram, Sponsor, Reddit, community links |

All source-only items must be built only after their behavior is defined for Windows, and must be marked incomplete until tested.
