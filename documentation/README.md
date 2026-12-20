# BlockAds Android — Exploration, Simulation and Walkthrough

Output folder for the exploration of the BlockAds 8.4.0 Android app in emulator `sle-test` and the Windows UI simulation.

## Emulator setup (reported at start)

- Android SDK at `C:\Users\yashp\AppData\Local\Android\Sdk`.
- AVD `sle-test`: Android 14 / API 34, Pixel 5 profile, 1080×2340, density 440, x86_64, default system image.
- Booted in the background with `emulator.exe -avd sle-test`; ADB helper at `tools/adbui.py`.
- Built `:app:assembleGithubDebug` with the project's current ML classifier changes and installed `app/build/outputs/apk/github/debug/BlockAds_8.4.0_github-x86_64-X64-debug.apk`; cleared app data and launched `app.pwhs.blockads`.
- Exploration used normal navigation only, safe emulator test apps (`SleProbe`, `Streaming Link Extractor`), sample domains (`example.com`, `ads.example.com`), and local traffic from opening `m.youtube.com`. No purchases, messages, real accounts or personal data were used.

## Windows version

Sift for Windows (WPF, .NET 10, version 0.2.0) is implemented in `src/` and `tests/`. See [`windows/README.md`](windows/README.md) for the current features, build steps, tests and honest limits, and [`../ImplementationPlan.md`](../ImplementationPlan.md) for the stage status. The other files in [`windows/`](windows/) are Stage 1 design and reference records; they are not the current feature list.

## Deliverables

1. **[INVENTORY.md](INVENTORY.md)** — screen and feature inventory with navigation steps, visible controls, reachable states, screenshot references and gaps.
2. **Simulation** — [`simulation/index.html`](simulation/index.html), [`styles.css`](simulation/styles.css), [`app.js`](simulation/app.js); run/build instructions in [`simulation/README.md`](simulation/README.md). No build step or dependencies; open `index.html` or serve the folder with `python -m http.server 8765 --bind 127.0.0.1`.
3. **Walkthrough** — [`walkthrough/blockads_walkthrough.mp4`](walkthrough/blockads_walkthrough.mp4) (MP4, 163.7 s, 720×1560) with timestamped screen index in [`walkthrough/INDEX.md`](walkthrough/INDEX.md) and recording script/timestamps alongside.
4. **[TEST_CHECKLIST.md](TEST_CHECKLIST.md)** — feature-by-feature status: simulated, partial, placeholder or not simulated.
5. **[ASSUMPTIONS_LIMITATIONS.md](ASSUMPTIONS_LIMITATIONS.md)** — assumptions, limitations, mocked/unavailable flows and Android-vs-simulation differences.

Supporting material:
- `screenshots/` — 54 emulator screenshots from onboarding, main tabs, dialogs, sub-screens and states.
- `tools/adbui.py` — ADB UI hierarchy/screenshot/tap/text helper used during exploration.

## What was inspected

Onboarding (7 pages, VPN permission state, notification permission dialog), Home (unprotected/protected/edit mode/tip), Statistics, Logs + detail sheet, Filter Setup + EasyPrivacy detail, Firewall (disabled/enabled, user/system tabs, search, app config sheet), Domain Rules (Whitelist/Blocklist/SNI, Add Domain + validation, presets, rule guide, import), Settings (all sections, DNS Server, DNS response dialog, Theme & Colors, Navigation, Language), ML Domain Classifier (enabled/paused/resumed, exceptions add/error, dynamic rules), in-app Browser chrome, and Test Ad Blocking external-browser handoff.

Uncaptured screens and states are listed in the inventory and checklist as placeholders or not simulated; they are not claimed as complete coverage.
