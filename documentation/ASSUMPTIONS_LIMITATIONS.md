# Assumptions, Limitations and Differences

## Assumptions

- Reference device is emulator `sle-test` (Pixel 5 profile, Android 14 / API 34, 1080×2340, x86_64 debug build, app version 8.4.0). Observed screens use the phone portrait layout.
- Colors, spacing, typography and icons were reconstructed visually from emulator screenshots and UI hierarchy dumps. Material 3 defaults and emulator system UI were approximated; the simulation is not pixel-identical.
- Sample stats and log values (`285` queries, `229` blocked, `80.4%`, `135.6K` rules, ML `292/132/1214.3 us`, destination rows, log rows) reflect the emulator session, not live data.
- The seven onboarding pages were implemented from captured pages; small copy/layout details on page 1 and page 7 are approximate.
- Filter counts other than EasyPrivacy and the Reason-for-Blocking category breakdown are plausible sample values; the totals shown in the emulator are preserved where observed.
- System Apps list shows 6 of the observed 34 apps; Rule Guide shows 7 representative rule types of 43.
- Language list shows the 10 languages plus System captured in the first viewport; more languages may exist below the fold on Android.

## Limitations and unavailable flows

- **No real VPN/DNS/firewall/proxy/ML engine**: all protection, filtering, rule changes, ML scoring, exceptions and dynamic rules exist only in browser memory.
- **No network calls**: filter downloads/updates, update checks, DNS leak test, ping/fastest DNS, GeoIP and cloud services are mocked or labelled unavailable.
- **External links not opened**: Test Ad Blocking, Telegram, Sponsor Us, Reddit, Telegram Channel/Chat and external browser actions show labelled dialogs instead of leaving the simulation. On the emulator, Test Ad Blocking opened the system WebView Browser Tester at `https://adblock.turtlecute.org/`; that site was not loaded in the simulation.
- **In-app browser content**: `m.youtube.com` is represented by a static, clearly labelled placeholder; only the observed bottom toolbar and sheets are reproduced. No real WebView, cookies, TLS or page content exists.
- **System dialogs and intents**: Android VPN consent, notification permission, battery optimization, file picker, clipboard, share sheet, app info, picture-in-picture and external app launch cannot be reproduced in a browser. They are simulated or labelled unavailable.
- **Uncaptured screens are placeholders**: HTTPS Filtering, Proxy & VPN, Tailscale, Root Proxy Mode, Automation Intent Control, App Management, Trusted networks, GeoIP Database, Port Rules, Data Export/Import, Export Local Logs, Check for updates, About/Sponsor/Reddit/Telegram destinations, Filter search, and Android dialogs for options whose content was not opened. Only their observed Settings rows/labels are reproduced.
- **States not reached**: loading/skeleton states, filter update/download progress and errors, firewall runtime prompt (`Ask when app connects`), saved-domain-rule list edge cases, import/update errors, and offline/network error messages.
- **Expanded layouts**: Android's wide-screen two-pane layouts (Home settings pane, Firewall list-detail) are not reproduced; the simulation is single-pane portrait.
- **No persistence**: refreshing the page or pressing Reset restores default in-memory state. State is not written to localStorage or files.
- **Test data on emulator**: the emulator session was left with VPN protected, Firewall master switch ON, and a test ML exception `example.com`; filter lists updated themselves and sample queries came from opening `m.youtube.com`. No real accounts, purchases, messages or personal data were involved.

## Differences between Android app and Windows simulation

| Area | Android app | Windows simulation |
|---|---|---|
| Platform | Native Android/Compose UI, local VPN service (`AdBlockVpnService`), foreground notification | Single HTML/CSS/JS page in browser; no service or system integration |
| Device frame | Full 1080×2340 screen | 412×892 phone frame inside a desktop workspace with a simulation control panel |
| Input | Touch, long-press, Android back gesture/button, system keyboard | Mouse clicks, wheel scrolling, keyboard input, `Esc` to close overlay |
| Navigation | Compose routes and system back stack; some screens are activities (Browser, external intents) | In-memory screen switch with bottom tabs/back buttons; no history stack |
| Browser | Real WebView loading `m.youtube.com`; external intent opens WebView Browser Tester | Static labelled mock page; toolbar/sheets only |
| Permissions | Real Android runtime consent (VPN, notifications, battery optimization) | Simulated dialogs/states and explanatory notes |
| Backend | Downloads filter lists, logs real DNS/VPN queries, ML runs in DNS path | Fixed sample data and local state toggles |
| Visual details | Material 3 with exact Android fonts/icons/animations | Approximate SVG icons, CSS Material styling and system fonts; animations simplified |
| Theme | System/Light/Dark/OLED + wallpaper Material You + accent | Theme and accent apply live to simulation; Dynamic Material You is simulated with selected accent |

## Coverage honesty

The inventory and checklist reflect only what was inspected in the emulator through safe normal use. Uncaptured screens and states are marked as placeholders or not simulated, not claimed as complete coverage.
