# BlockAds 8.4.0 — Windows UI Simulation

A local browser simulation of the screens and interactions observed in the Android app. It uses only HTML, CSS and JavaScript (no frameworks, build step, network calls or dependencies).

## Files

- `index.html` — shell: desktop panel, simulated phone frame, status bar and app root.
- `styles.css` — layout, Material-style colors, responsive phone frame, sheets/dialogs and states.
- `app.js` — in-memory state, screens, overlays and event handlers.

## Run on Windows

### Option A — double-click (simplest)

1. Open `documentation/simulation/`.
2. Double-click `index.html`. Edge or Chrome opens the simulation from `file://`.
3. No install or build is required.

### Option B — local static server (recommended if a browser restricts local files)

Open PowerShell or Git Bash in `documentation/simulation` and run:

```powershell
python -m http.server 8765 --bind 127.0.0.1
```

Then open `http://127.0.0.1:8765/index.html` in Edge or Chrome. Stop the server with `Ctrl+C`.

If `python` is not available, use any static server or Option A.

## How to use

- The simulation starts on the onboarding flow. Finish it with **Get Started** to reach Home (unprotected), then tap the central shield to enable protection (a simulated notification permission dialog appears).
- The desktop panel outside the phone has simulation-only controls:
  - **Show onboarding** — reloads the seven onboarding pages.
  - **Home (protected)** — jumps to Home with protection and Firewall enabled.
  - **Reset simulation** — resets all in-memory state.
- Phone navigation matches the app: bottom tabs **Home · Filter · Firewall · Domain Rules · Settings**, Home toolbar icons, back arrows and bottom sheets/dialogs. Use mouse click, scroll wheel and keyboard. `Esc` closes an open sheet/dialog.
- Controls work consistently with the observed behaviors: toggles switch state, chips filter lists, Add Domain validates and adds a local rule, ML exceptions validate, Firewall app rules update counts, Theme & Colors changes the simulation theme/accent, etc.

## Local vs mocked behavior

Everything is in memory and **no real network, VPN, DNS, proxy, file picker, clipboard, Android intent or external link is used**. The following are explicitly labelled as mocked, simulated or placeholders in the UI:

- All DNS queries, filter downloads/updates, GeoIP, update checks, data export/import, log export and language switching.
- VPN protection, Firewall enforcement, ML scoring/dynamic blocking and rule application.
- In-app browser page content (`m.youtube.com` is static placeholder content; only the observed browser bars are reproduced).
- Test Ad Blocking, Telegram, Sponsor, Reddit and other external links.
- Sub-screens that were visible as Settings rows but not opened during exploration (HTTPS Filtering, Proxy & VPN, Tailscale, Root Proxy Mode, Automation Intent Control, App Management, Trusted networks, Port Rules, etc.) open labelled placeholder information dialogs.

Sample numbers (queries `285`, blocked `229`, block rate `80.4%`, `135.6K` filter rules, ML `292/132/1214.3 us`, destination countries, log rows) come from the emulator session. They are not live measurements.

## Keyboard and device adaptation

- Android touch actions map to mouse clicks; scrolling maps to the mouse wheel or trackpad.
- Text entry uses the native browser input (e.g. Add Domain Param, ML exception domain, Rule Guide search, Import textarea).
- The phone frame is 412 × 892 CSS px like a Pixel 5 and stays scrollable on small windows. On narrow screens the layout stacks and the side panel moves above the phone.
- The simulation viewport is a single portrait phone; the real app's expanded/tablet two-pane layouts are not reproduced.

See [`../TEST_CHECKLIST.md`](../TEST_CHECKLIST.md) for coverage and [`../ASSUMPTIONS_LIMITATIONS.md`](../ASSUMPTIONS_LIMITATIONS.md) for known differences.
