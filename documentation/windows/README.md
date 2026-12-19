# Windows Version — Plan and Stage 1

**Status: Stage 1 (UI foundation) is built. Protection is not connected yet. Branding is a placeholder: "Sift".**

The plan was approved with defaults: WPF on .NET 10 (C#), Windows 11 x64 primary with Windows 10 22H2 x64 best-effort, neutral placeholder brand until permission is confirmed, English first (Vietnamese planned), no app-specific endpoint calls without approval.

See [`STAGE1_REPORT.md`](STAGE1_REPORT.md) for what Stage 1 contains, how to run it, what was verified, and what is still missing.

| File | Purpose |
|---|---|
| [`STAGE1_REPORT.md`](STAGE1_REPORT.md) | Stage 1 deliverables, run instructions, test record, gaps, next stage |
| [`STAGE2_SPIKE_RESULT.md`](STAGE2_SPIKE_RESULT.md) | Stage 2 Go DNS engine Windows spike: port fixes, headless loopback helper, test results, gaps (not wired into the app yet) |
| [`WINDOWS_PLAN.md`](WINDOWS_PLAN.md) | Recommended framework, backend reuse and gaps, Windows UI/UX plan, accessibility, architecture, stages, tests, risks |
| [`FEATURE_INVENTORY.md`](FEATURE_INVENTORY.md) | Complete feature and screen inventory from screenshots, walkthrough, and Android source; permissions map; visual tokens |
| [`SCREEN_MAP.md`](SCREEN_MAP.md) | Navigation tree, sub-flows, wide-screen behavior, Windows interaction mapping |
| [`ASSUMPTIONS.md`](ASSUMPTIONS.md) | Assumptions, missing information, proposed defaults, and approval checklist |
| [`screenshots/`](screenshots/) | Windows reference captures (Stage 1 is only a partial set) |

## Quick start

```powershell
dotnet build Sift.slnx
dotnet test tests/Sift.Core.Tests/Sift.Core.Tests.csproj
dotnet test tests/Sift.Ui.Tests/Sift.Ui.Tests.csproj   # FlaUI smoke tests; opens the app window
dotnet run --project src/Sift.Desktop
```

## Source layout

```text
Sift.slnx
├─ src/Sift.Core/            models, settings, rule validation/import, ML exceptions, JSON stores
├─ src/Sift.Desktop/         WPF app: themes, views (DataTemplates), view-models, theme manager
├─ tests/Sift.Core.Tests/    xUnit tests (43 passing)
├─ tests/Sift.Ui.Tests/      FlaUI UI smoke tests (9 passing; launches Sift.exe with a temp data folder)
└─ native/sift-engine/     Stage 2 Go DNS engine spike helper (loopback only, not wired to the app)
```

## Recommendation in one minute

- **Framework:** WPF on .NET 10 (C#), with custom Material 3 styles, MVVM, SQLite, WebView2, and a Windows service/helper for real DNS filtering.
- **Why:** best fit on this machine for Windows 10/11, high-fidelity custom Material 3 UI, per-monitor DPI, keyboard and screen-reader support, and native service/tray/firewall integration.
- **Backend:** reuse the Go DNS engine through a Windows helper if the Stage 2 build spike passes. Port the pure-Kotlin ML classifier to C# with parity tests. Do not claim system protection until the service, DNS changes, and tests are real.
- **Hard limit:** Android’s `VpnService`, root/iptables mode, per-app UID firewall, APK updater, widgets, Quick Settings tile, and Tasker integration have no direct Windows equivalents. These will be mapped or documented as partial/unavailable, not faked.

## Existing reference material

- [`../INVENTORY.md`](../INVENTORY.md) — emulator exploration inventory
- [`../TEST_CHECKLIST.md`](../TEST_CHECKLIST.md) — simulation coverage checklist
- [`../ASSUMPTIONS_LIMITATIONS.md`](../ASSUMPTIONS_LIMITATIONS.md) — simulation limits
- [`../screenshots/`](../screenshots/) — 54 emulator screenshots
- [`../walkthrough/INDEX.md`](../walkthrough/INDEX.md) — recording and timestamps
- [`../simulation/`](../simulation/) — browser-based UI simulation (reference only; not the Windows product)
