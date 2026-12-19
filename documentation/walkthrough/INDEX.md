# Emulator Walkthrough — Video and Timestamped Screen Index

- Video: [`blockads_walkthrough.mp4`](blockads_walkthrough.mp4) — MP4 (MP42), 720×1560, 3 Mbps, 163.7 seconds, ≈17 MB.
- Recording script: [`record_walkthrough.sh`](record_walkthrough.sh) — uses `adb shell screenrecord` on emulator `sle-test` and logs relative timestamps to [`walkthrough_timestamps.txt`](walkthrough_timestamps.txt).
- Device: Android 14 (API 34) emulator `sle-test`, package `app.pwhs.blockads`, debug build 8.4.0.

## Timestamped index

| Time | Screen / feature shown | Notes |
|---|---|---|
| 00:02 | Home — Protected | Firewall badge on, Local VPN + DNS pills, Total Queries 285 / Blocked 229 / Block Rate 80.4% / Filter Rules 135.6K. |
| 00:07 | Statistics — Overview | All-time/today cards, block rate, activity chart, range tabs. |
| 00:13 | Statistics — scrolled | Traffic Destinations (Russia 10, China 2, 12 queries) and Reasons for Blocking header. |
| 00:20 | Logs | All/Blocked/Allowed tabs, All Time/All Apps filters, request rows with Block/Unblock. |
| 00:25 | Log detail sheet | `34.8.226.60`, Allowed, Query Type UDP, Response Time N/A, App Unknown, Resolved IP, Blocked By connection, "Block this domain". |
| 00:33 | Filter Setup | Chips, five built-in filter cards, rule counts and Star buttons. |
| 00:40 | EasyPrivacy detail | Enabled status, 51.7K rules, last updated, Update button, rule breakdown. |
| 00:46 | Firewall — System Apps | Enabled firewall, Ask when app connects, System Apps list. |
| 00:49 | Firewall — User Apps | User Apps tab and the three test app rows. |
| 00:55 | Firewall app config sheet | SleProbe sheet with Configure Rule, Block Wi-Fi, Block Mobile Data, Schedule. |
| 01:02 | Domain Rules — Whitelist | Empty state "No whitelisted domains", toolbar icons, Add Domain FAB. |
| 01:05 | Domain Rules — Blocklist | Empty state "No blocklisted domains". |
| 01:12 | Quick Rule Presets | Sheet with rule packs and `Add 0 rules` button. |
| 01:20 | Rule Types & Syntax Guide | Search, category chips, rule cards (HOST-SUFFIX, HOST, etc.). |
| 01:26 | Add Domain form | Cancel/Save, HOST-SUFFIX, Param, Policy chips, Target App, rule preview. |
| 01:40 | Add Domain — test input | Test domain `ads.example.com` typed, `REJECT` selected, preview shows `HOST-SUFFIX,ads.example.com,REJECT`. Test data only; not saved. |
| 01:43 | Add Domain — cancelled | Returned to Domain Rules without saving. |
| 01:47 | Home | Protected state after leaving Domain Rules. |
| 01:55 | In-app Browser | `m.youtube.com` loaded in app WebView with Home / Site Info / Shield 2 / Floating video / Menu toolbar. |
| 02:01 | Home — edit mode | Pencil mode with Remove badges and OK. |
| 02:08 | Settings — Protection | DNS Server, DNS response type, Lightweight Mode, ML Domain Classifier, Auto-reconnect, SafeSearch, YouTube Restricted Mode. |
| 02:14 | ML Domain Classifier | Enabled status, 292 evaluated / 132 blocked / 1214.3 us, enable switch, pause chips, exceptions. |
| 02:19 | ML — paused | Tap 15 min: status Paused, "Paused until …" and Resume chip. |
| 02:22 | ML — resumed | Tap Resume: status Enabled again. |
| 02:35 | Theme & Colors | System/Light/Dark/OLED options, accent swatches, Dynamic Material You switch. |
| 02:40 | Home | End of walkthrough. |

## Blocked / unavailable items in the recording

- **Test Ad Blocking** and **Telegram** toolbar links were not opened during recording (external app/site; recorded outside the app, see inventory and `screenshots/20_test_ad_blocking.png`).
- **Firewall runtime permission prompt**, **Port Rules**, **Firewall overflow menu**, **saved domain rule list**, **Import confirmation**, **filter download/update progress**, **DNS leak result**, **settings option dialogs**, **data export/import**, **update check**, and **external community links** were not demonstrated because they were not reachable/captured in the safe emulator session or require external services/permissions.
- No personal accounts, messages, purchases, or production data were used; only emulator test apps and sample domains appear.
- The video was recorded in one continuous take; short pauses occur on each screen. A few UI transitions (e.g. keyboard hide in Add Domain) are included as performed on the emulator.
