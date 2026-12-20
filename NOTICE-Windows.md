# Windows Port — Modification Notice

This repository contains a Windows desktop port under `src/` and `tests/` that is derived from the BlockAds Android project.

- **Upstream project:** BlockAds (Android), licensed under the GNU General Public License v3.0. See the root `LICENSE` file.
- **Windows changes:** New C# / WPF and service source code (projects `Sift.Core`, `Sift.Desktop`, `Sift.Service`, `Sift.Admin`, and tests `Sift.Core.Tests`, `Sift.Ui.Tests`, plus the Go helper `native/sift-engine`) written for Windows. Sift for Windows is version 0.2.0. Android-only components (`VpnService`, root/iptables mode, widgets, Quick Settings tile, Tasker automation, APK updater) are not part of the Windows build.
- **Date:** 20 December 2026.
- **Branding:** The Windows application uses the **Sift** name and mark. The BlockAds / YS BlockAds name, shield logo, and launcher icon are not used.

The Windows port is distributed under the same GPL-3.0 terms as the upstream project. The full corresponding source is this repository.
