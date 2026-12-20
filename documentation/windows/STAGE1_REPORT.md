# Windows Version — Stage 1 Report (UI Foundation)

**Historical snapshot of Stage 1, built and checked on this Windows 11 machine (19 December 2026). Later stages added the Windows service, firewall, browser, HTTPS filtering, Tailscale, VPN tools and the remainder features. See [`README.md`](README.md) and [`../../ImplementationPlan.md`](../../ImplementationPlan.md) for the current state; the "Deferred features" list below describes only Stage 1.**

Plan approved with defaults. Branding is a neutral placeholder: **Sift** with a generic lock/shield mark. No BlockAds name, shield logo, or launcher icon is used.

## 1. What was built

| Project | Purpose |
|---|---|
| `Sift.slnx` | .NET 10 solution (new `.slnx` solution format) |
| `src/Sift.Core` | Models, settings, domain rule validation/preview, import parser, ML exception rules, DNS provider catalog, JSON storage |
| `src/Sift.Desktop` | WPF app (net10.0-windows), MVVM with `CommunityToolkit.Mvvm` 8.4.2; assembly/exe name `Sift` |
| `tests/Sift.Core.Tests` | xUnit tests for validation, import, ML exceptions, and storage |

### Screens and flows in this build

- **Onboarding** (7 pages): intro, DNS choice, background-protection explanation, notifications, startup, crash-report opt-in, finish. Window size, `Back`, `Next`, `Skip`.
- **Shell**: 5 tabs (Home, Filter or Proxy, Firewall, Domain Rules, Settings) with a left/right rail on windows ≥ 600 DIP and a bottom bar below 600 DIP. Per-tab page stacks.
- **Home**: honest "Not connected" state (no protection), zero metrics, feature chips, tip card (dismiss saved), dashboard edit mode (remove/add widgets, saved), navigation to Statistics/Logs, "not available" sheets for browser and test page.
- **Statistics**: zero summary, range chips, chart empty state, destinations/reasons empty states.
- **Logs**: All/Blocked/Allowed chips, empty state, Clear disabled.
- **Filter**: search, category chips, empty state ("arrives in Stage 2"), Add/Update info sheets.
- **Firewall**: disabled master switch, explanation of WFP and the mobile-data difference, tabs/chips, empty state, Port Rules info sheet.
- **Domain Rules**: Whitelist / Blocklist / SNI Proxy tabs, search, local rule list, Add/Edit sheet with rule type list, parameter, policy chips, live `TYPE,param,POLICY` preview, inline validation, duplicate check, Delete confirmation, Import sheet (text paste with error and duplicate reporting), presets/reorder/guide info sheets, SNI placeholder.
- **Settings**: sectioned list (Protection, Advanced & Proxy, Applications, Filters, Interface, Notifications, Privacy & Diagnostics, Data, About, Community) with 40+ rows. Wide layout is list + detail (45/55); compact layout drills in with a Back header.
- **DNS Server** detail: saved setting card, provider list, response-type sheet (NXDOMAIN / REFUSED / Custom IP with IPv4 validation), info sheets for leak test/ping/fastest.
- **ML Domain Classifier** detail: enable switch, pause 15 min / 1 hour / 24 hours and Resume (time-based), exceptions add/remove with validation, dynamic rules empty state with Allow/Remove/Clear, real zero metrics.
- **Theme & Colors**: System / Light / Dark / OLED, accent presets, Dynamic (uses Windows accent color), custom hex with validation. Applies live.
- **Navigation settings**: labels, capsule style, reduce motion (saved; no animation exists yet), secondary tab (Filter or Proxy placeholder), position (Left/Right/Bottom).
- **Language**: English only in this build, with a note that Vietnamese is pending translation review.
- **About**: placeholder-brand notice, version, GPL-3.0, attribution, privacy, local data path.
- **Deferred features** (HTTPS Filtering, Proxy & VPN, Tailscale, Root Proxy, Automation Intent, App Management, Trusted networks, GeoIP) show an honest "not available in this build" sheet or placeholder page.
- **Overlays**: bottom sheets (max width 560 DIP) and centered dialogs (max width 400 DIP), scrim click / Esc to close, Tab cycles inside, focus moves in and returns to the trigger.
- **Snackbar** for save/delete/import/reset results.

### Persistence

- Settings: `%LOCALAPPDATA%\Sift\settings.json` (theme, accent, DNS choice, response type, ML settings and exceptions, toggles, window size/position).
- Domain rules: `%LOCALAPPDATA%\Sift\rules.json`.
- Atomic writes (temp file then move). Corrupt/missing files fall back to defaults.
- `SIFT_DATA_DIR` overrides the data folder (used for isolated test runs).

### Design system

- Source color tokens from `Color.kt` / `Theme.kt` in `Themes/Light.xaml`, `Dark.xaml`, `Oled.xaml`; accent colors computed at runtime (`Services/ThemeManager.cs`), including WCAG-based on-color choice and a High Contrast mapping via `SystemColors`.
- Material-style styles in `Controls.xaml`, `NavigationStyles.xaml`, `ScrollBars.xaml`.
- Typography uses Windows fonts (`Segoe UI Variable Text`, fallback `Segoe UI`) — Roboto is **not** bundled yet.
- Icons use built-in Windows icon fonts (`Segoe Fluent Icons` / `Segoe MDL2 Assets`); no original app assets are copied.

### Keyboard

- `Ctrl+1`…`Ctrl+5`: select tab. `Ctrl+,`: Settings.
- `Alt+Left`, mouse Back button, `Esc` (when no overlay): go back / return to Home.
- `Esc`: close the top sheet or dialog.
- `F6`: move focus between navigation and content.
- `Tab`/`Shift+Tab` with a visible focus ring; overlay traps focus.

## 2. What is NOT real yet

- No filtering engine, no DNS server, no network traffic is filtered. Home always shows "Not connected".
- No filter list download or catalog; no query logs, statistics data, or GeoIP.
- No Windows service, system DNS changes, UAC flow, firewall (WFP), tray icon, startup task, notifications, crash reporting, or in-app browser.
- No rule presets, rule guide, priority reorder, per-app targeting, SNI behavior, file-based import/export, or backup encryption.
- No Vietnamese UI yet.
- No Roboto font bundle yet.
- **FlaUI UI smoke tests** now exist in `tests/Sift.Ui.Tests` (9 tests, all passing on 19 December 2026): onboarding (full and skip), start-up to Home, tab switching, rule add and delete, DNS response sheet, reset dialog, and compact layout.
- No screenshots of every screen/state yet; one reference capture is saved in `documentation/windows/screenshots/stage1_home_compact.png`.

## 3. How to build and run

```powershell
# From the repository root
dotnet build Sift.slnx
dotnet test tests/Sift.Core.Tests/Sift.Core.Tests.csproj
dotnet run --project src/Sift.Desktop
```

The debug executable is `src/Sift.Desktop/bin/Debug/net10.0-windows/Sift.exe`.

## 4. Checks performed for Stage 1

| Check | Result |
|---|---|
| `dotnet build Sift.slnx` (Debug) | Passed, 0 errors |
| `dotnet test tests/Sift.Core.Tests` | Passed: 43 tests (domain rule sanitize/validate/preview across 9 rule types, import parser, ML exception validation, settings/rules storage round trip, corrupt-file fallback) |
| App start with fresh data folder | Onboarding step 1 shown, dark theme (Windows system theme) |
| Onboarding Next through all 7 pages, crash opt-in radio, Get Started | Passed; shell opened with Home |
| Home wide layout (1164 px) | Two-pane layout, toolbar, zero values, tip shown |
| Onboarding → Skip path | Not re-tested after fixes (same Finish command as Get Started) |
| Theme & Colors: select Light, then Blue accent | Applied live; verified by screenshot |
| Domain Rules → Add Domain with empty parameter | Preview shown, inline error "Enter a domain name.", no rule saved |
| Add Domain with `https://Example.COM/path` | Saved as `HOST-SUFFIX,example.com,REJECT`, snackbar "Rule saved.", `rules.json` written |
| Restart app | Rule still listed (`1 rule`); saved settings loaded |
| ML Classifier: enable, add exception `https://Ads.Example.com/x` | Saved as `ads.example.com`; invalid input `not a domain` shows inline error; zero metrics |
| DNS Server → response type Custom IP `300.1.1.1` then `0.0.0.0` | Invalid IP shows inline error; valid IP saved, row and card updated, snackbar shown |
| Reset settings: open dialog, Cancel, open again, Reset | Cancel closes without change; Reset restores defaults (theme back to System), rules kept, snackbar shown |
| Compact layout at 424 px width | Bottom nav with 5 tabs, single-column Home, starts on Home |
| Compact Settings drill-down (ML) and Back to Settings | Passed |
| Keyboard `Ctrl+2`, `Ctrl+5` | Switched to Filter and Settings |
| Open "Set up protection" sheet, then `Esc` | Sheet closed, focus returned |
| Overlay focus | Focus ring appeared on the sheet close button when the sheet opened |

### Accessibility checks (19 December 2026)

See section 4a below for Narrator/UIA, 200% scaling, High Contrast and OLED results.

### Not checked yet (must be listed as gaps until done)

- `Alt+Left`, mouse back button, `F6`, `Ctrl+,`, `Esc` back navigation (implemented, not exercised in the session).
- Import sheet, rule edit/delete dialogs, add-filter/edit filter state, Logs/Statistics/Filter/Firewall pages on screen, About/Language/Navigation pages on screen.
- Window placement restore is implemented; only the forced 440×800 restore was checked.
- Windows 10 22H2 run (no VM available here).
- FlaUI smoke tests exist and pass; they cover start-up, onboarding, tabs, rule add/delete, DNS and reset dialogs, and compact layout. Themes, accessibility, keyboard and import/edit flows are still manual-only.

## 4a. Accessibility checks (19 December 2026)

Test runs used the Debug build with a temporary data folder (`SIFT_DATA_DIR`). No settings file on the PC was changed except the temporary High Contrast toggle below.

### Narrator reading (UI Automation tree audit)

Narrator's spoken voice cannot be captured here, so the check audited what Narrator reads: the Windows UI Automation tree of the running app. A script walked every visible element on each screen and reported: (a) buttons, edits, check boxes, radio buttons, lists, and list items with no accessible name; (b) text elements that contain icon-font (private-use) characters.

Screens audited: Home, Filter, Firewall, Domain Rules, Settings list, Sheets (Add rule, Import, Presets, DNS response type, Set up protection), Settings details (DNS Server, ML Domain Classifier, Theme & Colors, Navigation, Language, About, HTTPS Filtering, App Management, GeoIP Database), Reset settings dialog, Logs, Statistics.

Problems found and fixed:

1. **Icon glyphs were read as garbage text.** Every decorative Segoe Fluent Icons glyph was a plain `TextBlock`, so it appeared in the tree as a Text element with a private-use character. Fix: new `Views/IconTextBlock.cs` (a `TextBlock` that creates no automation peer), used for all glyphs in the views, overlay and button templates. The audit now finds 0 glyph text elements.
2. **Unnamed scrollbar buttons.** The slim scrollbar template had no names for its page up/down/left/right repeat buttons (they appear on Settings, sheets and long pages). Fix: names added in `Themes/ScrollBars.xaml` ("Scroll up page", "Scroll down page", "Scroll left page", "Scroll right page").
3. **Home scroll areas were announced as the view-model class name** ("Sift.Desktop.ViewModels.Pages.HomeViewModel"). Fix: named the Home scroll areas "Home", "Protection status" and "Dashboard widgets" in `Views/HomeTemplates.xaml`.
4. **Result snackbar was not a live region.** `AutomationProperties.LiveSetting` was on a non-peer container. Fix: `LiveSetting="Assertive"` is now on the snackbar text itself in `MainWindow.xaml`, so Narrator announces save/delete messages.

Re-run after fixes: 0 unnamed interactive elements and 0 glyph text elements on all listed screens. The only unnamed interactive controls left are the scrollbar thumb (drag handle, not a button) and the "Cancel"/"Close" title-bar buttons, which are system-provided.

Known cosmetic gap: the Settings list rows are wrapped in non-focusable `DataItem` elements whose automation name is the item class name (e.g. `SettingsNavItem`). Narrator focuses the named buttons inside them, not the wrappers, so this is not read in normal Tab navigation, but it is still visible in flat tree dumps.

### 200% display scaling

Real display scaling was not changed on this PC (a system display change would need sign-out and would disturb the user). WPF scales all sizes in device-independent pixels and the manifest declares Per-Monitor V2 DPI awareness, so 200% on a 1920×1080 screen gives the same logical layout as a 960×520 window at 100%. The app was run at 960×520 logical pixels (restored window bounds) and checked on Home, Domain Rules, the Add rule and Import sheets, Settings, and ML Domain Classifier.

Problems found and fixed:

1. **Window minimum height was too tall.** `MinHeight="640"` was larger than the 520 DIP work area at 200% on 1080p, so the window could not fit the screen. Fix: `MinHeight="480"` in `MainWindow.xaml`.
2. **Add rule and Import sheets cut off their buttons.** The sheets used a fixed 380 DIP scroll area, so at short window heights the Cancel/Save/Import row fell below the window edge and could not be clicked. Fix: both sheets in `Views/OverlayTemplates.xaml` are now capped to the overlay host height (`MaxHeight` bound to the host), with the title fixed at the top, the action row fixed at the bottom, and only the form area scrolling. Verified at 960×520: Cancel/Save/Import row stays visible; the form scrolls.

Result: Home, Domain Rules, both sheets, Settings list + detail, and ML Domain Classifier are usable at 960×520 logical pixels; long content scrolls inside its pane. A reference capture is saved in `documentation/windows/screenshots/stage1_scaling200_emulated_settings_ml.png`.

### Windows High Contrast

Windows High Contrast was switched on through `SystemParametersInfo(SPI_SETHIGHCONTRAST)` with the default High Contrast Black theme (`hcblack.theme`), and switched off afterwards. The registry `Flags` value was restored to its original 126 and the original theme (`Custom.theme`) is active again.

Checked screens: Home, Settings with Theme & Colors detail, Reset settings dialog.

Problems found and fixed:

1. **Selected navigation items and option tiles used Highlight text on a Highlight fill** (invisible). Fix in `Services/ThemeManager.cs`: in High Contrast, `PrimarySoftBrush` (selected-row fill) maps to `SystemColors.WindowBrush`; selection is shown by the Highlight outline and Highlight text instead.
2. **Danger button had a hard-coded white label.** In High Contrast Black, `ErrorBrush` becomes white and white text became unreadable. Fix: new `OnErrorBrush` token in `Light.xaml`, `Dark.xaml`, `Oled.xaml` (white / black / black) and mapped to `SystemColors.WindowBrush` in High Contrast; `DangerButton` uses it. The Reset button is readable in both normal and High Contrast modes.

Result with High Contrast Black: black background, white text, cyan Highlight for primary buttons, selected nav, toggles and focus rings; outlined cards; dialog readable; disabled and secondary text readable. Settings list icon tiles keep their decorative colors in High Contrast (not changed to system colors). They are decorative only; all text and controls follow system High Contrast colors.

### OLED theme

Set `ThemeMode` to Oled and checked Home, Domain Rules with the Add rule sheet, and Settings with the Theme & Colors detail (the selected OLED card and accent chips render correctly). Cards, borders, input fields, switches, chips, check marks and scrollbars stay visible on the pure black background; text uses the light OLED palette. No visual problem found.

## 5. Next stage (not started)

**Stage 2 — Core engine (local):** Go `tunnel` Windows build spike, loopback DNS, filter download/compile from approved sources, rule parser/presets, C# ML classifier port with parity tests from Kotlin vectors, SQLite logs/stats, DNS provider configuration. No endpoint or filter list calls will be made without authorization; no system changes without consent.
