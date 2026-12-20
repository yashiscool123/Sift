# Assumptions and Missing Information — Windows Port

**Status: historical Stage 1 record. The plan was approved with the proposed defaults and the app is implemented. See [`README.md`](README.md) for current behavior and limits.**

These items had to be confirmed before or during Stage 1. Each has a proposed default so work could continue after plan approval.

## A. Assumptions used in the plan

| ID | Assumption | If this is wrong |
|---|---|---|
| A1 | The phone app is the reference. The Android TV module is out of scope. | TV screens and D-pad navigation would add a separate UI flow and test set. |
| A2 | Target is **Windows 11 x64 and Windows 10 x64 22H2**. Windows 10 22H2 support is best-effort; Windows 10 LTSC/Enterprise is the fully supported Windows 10 option. | Arm64 or LTSC-only changes build/publish and test targets. |
| A3 | The Windows app is a desktop window, not a phone-shaped frame. It uses the same 600 DIP responsive breakpoint as Android for rail vs bottom navigation and two-pane layouts. | A fixed phone-sized window would be simpler but would not use desktop space well. |
| A4 | Source design tokens (`Color.kt`, `Theme.kt`, `Type.kt`) win over screenshot approximations. Screenshots are 1080×2340 at 440 dpi, so dimensions are converted to DIPs rather than copied as raw pixels. | If screenshots are the strict visual target, spacing/colors will need a pixel-by-pixel pass. |
| A5 | Material 3 look is kept with WPF custom styles; native Windows title bar stays. | A fully custom chrome would reduce native Snap/accessibility behavior. |
| A6 | Roboto (Apache 2.0) may be bundled with its license; Segoe UI Variable/Segoe UI is the fallback. Product vector drawables follow the project’s GPL-3.0 license; Material Symbols are Apache 2.0. | If you want no third-party fonts/icons, we use Segoe UI and hand-drawn paths only. |
| A7 | Original BlockAds/YS BlockAds name, shield logo, and launcher icon need your permission. Until confirmed, use a distinct placeholder name and generic shield mark. | Confirming permission allows the original branding; otherwise a new name/icon is required. |
| A8 | The Windows app is a derivative of a GPL-3.0 project. Source, license text, attribution, and “modified for Windows” notices will be included. | A different license target must be checked for compatibility before distribution. |
| A9 | The Go `tunnel` engine is the preferred filtering backend, but Windows support is unverified until the Stage 2 build spike. | A failed spike means a new helper or C# DNS proxy; parity and schedule change. |
| A10 | The ML classifier is ported from Kotlin to C# with the same token weights, thresholds, and edge-case behavior, verified by shared test vectors. It is not hosted on a JVM. | Running Kotlin on a JVM would add a runtime and complexity; changing weights would change behavior. |
| A11 | Release builds show only real data. Demo/sample data appears only in test builds with a visible banner. | Showing sample data in the normal UI would violate the “do not disguise mock data” requirement. |
| A12 | No third-party accounts are required for the first release. ProtonVPN/Tailscale/account features are deferred unless explicitly prioritized and authorized. | Account features add credential storage, 2FA, API, and privacy work. |
| A13 | The first release targets **English + Vietnamese**, matching the languages actually shipped by the current Android build (`localeFilters` = `en`, `vi`). The Android Language screen shows more names, but those translations are not shipped in this build. | More languages require translation and review; they should not be listed as available until translated. |
| A14 | Closing the window closes the UI. If the Windows service is installed, protection continues in the background and a tray icon remains. No silent “close to tray” behavior. | A tray-first app changes startup, close, and onboarding behavior. |
| A15 | System DNS changes and service installation require UAC. No silent system modification is allowed. | A non-admin portable mode can run only local tests/UI and must be labelled as not system-protected. |
| A16 | Existing app-specific endpoints may be used only with your authorization; otherwise public/approved alternatives or local-only behavior are used. | Missing authorization disables DNS leak test, default catalog seeding, and some update checks. |

## B. Missing or unclear information

| ID | Question | Why it matters | Proposed default |
|---|---|---|---|
| Q1 | Do you have permission to use the **BlockAds / YS BlockAds name, shield icon, launcher graphic, and other brand assets**? Which product name should Windows show? | Branding and trademark permission gate the app name, icon, About screen, and installer. | Use a neutral placeholder name/icon until you confirm in writing. |
| Q2 | Which Windows 10 edition/version is the real minimum: 22H2 consumer, LTSC 2021, or Enterprise? Arm64 too? | .NET 10 officially supports Windows 10 LTSC/Enterprise; 22H2 consumer is past general support. Arm64 needs a separate publish and test. | Windows 11 x64 primary; Windows 10 22H2 x64 best-effort, x64 only. |
| Q3 | Should the first release include real system-wide protection, or start as UI + local test engine? | This controls whether Stage 3 (service/UAC/DNS) is in the first release. | Build Stages 1–3 before calling the first release “protected”. |
| Q4 | Are `complier.pwhs.app`, `edge-dns.pwhs.app`, the default filter catalog, and the GitHub release endpoints authorized for the Windows app? | These are app-specific backends. Using them without permission is unsafe, and they can change or be unavailable. | Do not call unapproved endpoints. Use local filtering and authorized sources; disable leak test/catalog features with a clear message. |
| Q5 | Which filter lists are approved for default seeding, and are their licenses compatible with GPL-3.0 distribution? | List licenses vary (for example CC BY-SA, GPL, or custom terms). | Start with no bundled third-party list until license review; use an explicit built-in test list only for tests. Ship user-approved downloads. |
| Q6 | Should the app be **BlockAds** (repo name) or **YS BlockAds** (request name)? | Affects window title, installer, about, notifications, data folder. | Use “BlockAds” only if brand permission is confirmed; otherwise a placeholder. |
| Q7 | Language scope: English + Vietnamese only, or all languages shown on the Android Language screen? | Untranslated names would be misleading. | English + Vietnamese in the first release; other languages marked unavailable. |
| Q8 | What should Windows do for **Firewall**, given that PCs usually have Wi-Fi/Ethernet and not mobile data? | Android has “Block Wi-Fi” and “Block Mobile Data”. A literal copy is not meaningful on many PCs. | Keep Wi-Fi/Ethernet blocking; hide or disable “Block Mobile Data” with a short explanation; add WFP firewall only after Stage 5 design. |
| Q9 | Are **HTTPS Filtering, Proxy & VPN, Tailscale, ProtonVPN, Tor, and App Management** required in the first release? | Each is a large subsystem with admin, driver, certificate, or account implications. | Defer to Stage 6 or later; show “Not available in this build” instead of mock screens. |
| Q10 | Is **Android backup import** required, or is a new Windows export/import enough? | Backup formats may contain Android-specific fields and encryption details. Cross-platform import needs a format review. | New Windows JSON export/import with optional passphrase encryption; Android import only after a format audit. |
| Q11 | Should the app support **auto-update**? If yes, through what signed installer/MSIX and certificate? | Silent unsigned update is not acceptable; signing and hosting decisions belong to you. | Manual “Check for updates” opens the release page; add signed installation later. |
| Q12 | Should **crash reporting** exist on Windows? If yes, which Sentry project/DSN and consent text? | Android uses an opt-in Sentry DSN; Windows needs its own if enabled. | Off by default; local diagnostic log export only unless you provide a DSN. |
| Q13 | Should **Trusted Wi-Fi** read the current SSID automatically (may need Windows location permission) or use manual SSID entry? | Windows 11 can restrict SSID access behind location permission. | Manual SSID list first; optional location-based detection if you approve the permission flow. |
| Q14 | Should **system DNS** change all adapters or only selected ones? How should VPN adapters be handled? | Wrong DNS selection can break connectivity or conflict with VPNs. | Change only the primary active non-VPN adapter, with backup/restore and explicit adapter display; allow advanced selection later. |
| Q15 | Is **DNS leak test** required? It depends on an external resolver endpoint (`edge-dns.pwhs.app`). | Without an authorized endpoint, a “leak test” would be fake. | Omit until endpoint authorization; keep ping/fastest DNS and show the gap. |
| Q16 | Should the Windows app include **Vietnamese** UI from day one, and who reviews translations? | Translation quality needs review; Android already has `values-vi`. | Reuse `values-vi` strings where exact and mark the language as beta until reviewed. |
| Q17 | Should the build include an installer (MSI/MSIX) and code signing? | Unsigned installers trigger SmartScreen; signing needs a certificate. | Develop as a self-contained build; add an installer and signing only when you provide certificate/release details. |

## C. Proposed defaults for quick approval

If you reply **“Approve plan with defaults”**, I will proceed with:

1. **Framework:** WPF on .NET 10, C#, MVVM, x64 self-contained.
2. **OS:** Windows 11 x64 primary; Windows 10 22H2 x64 best-effort.
3. **Branding:** neutral placeholder name/icon until you confirm permission for BlockAds/YS BlockAds branding.
4. **Name:** “Sift” for the Windows app (user confirmed on 19 December 2026).
5. **Language:** English first, Vietnamese second.
6. **First release scope:** Stages 1–4 plus browser if Stage 2 engine spike passes; Firewall/WFP and advanced modules after that.
7. **Backends:** no app-specific endpoint calls without approval; local engine and authorized public/list sources only.
8. **Data:** real data only; no sample numbers in release builds.
9. **System changes:** explicit UAC consent, DNS backup/restore, no silent changes.
10. **License:** GPL-3.0 with attribution and Windows-modification notice.

## D. Approval checklist

- [ ] I approve **WPF on .NET 10** (or I specify another framework).
- [ ] I confirm the **Windows targets** and architectures.
- [ ] I confirm **brand permission** and the product name to display.
- [ ] I approve the **stage order** and know which advanced modules are deferred.
- [ ] I confirm **backend and filter-source authorization**.
- [ ] I confirm the **language scope**.
- [ ] I understand that Android VPN/root/firewall features cannot be copied one-to-one and will be documented as different or incomplete until tested.

Once approved, coding starts with **Stage 1: UI foundation**, with a first demo limited to the shell, design system, navigation, and the screens listed in the stage plan.
