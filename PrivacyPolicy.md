# Sift Privacy Policy

Last updated: 25 December 2026

Sift is an ad-blocking and privacy application for Android phones, Android TV, and Windows. This policy explains what data Sift handles and how it is used. Sift has no user accounts and does not sell or share personal data.

## Data stored on your device

Sift stores the following data only on your device:

- Settings and preferences (for example DNS choice, theme, filter updates, VPN/proxy profiles, firewall rules, custom DNS rules, whitelist, and ML classifier exceptions and dynamic rules).
- DNS query logs and connection logs, if logging is enabled. You can clear them or limit their retention in the app.
- Enabled filter list files, compiled filter databases, and cached app rules.
- Local diagnostic logs, if diagnostic logging is enabled.
- Crash reports kept locally until they are sent or deleted.
- VPN/proxy configuration profiles and credentials you add. On Android, credentials are encrypted with the app's credential cipher. On Windows, profiles and settings are stored in your local app data folder.
- Backups you export yourself. Backups are saved where you choose and can be encrypted with a passphrase.
- Website data and browser settings used by the built-in browser on Android, which stay on your device and can be cleared in the app.

Removing the app deletes its local app data from the device, subject to normal operating system and backup behaviour.

## Permissions and system access

**Android phones**

- Internet, network state, and Wi-Fi state: download filter lists, check and install updates, fetch VPN/proxy catalogs and configs, use VPN/proxy servers, and run DNS filtering.
- VPN service permission: Sift uses Android's VPN API to run the local DNS filter, or the selected proxy/VPN profile when you connect. The app does not route your traffic to Sift servers.
- Foreground service, notifications, wake lock, and boot completed: keep filtering active and restore it after restart if you enable that option.
- Location (fine and coarse): used to read the current Wi-Fi network name for trusted networks on newer Android versions. Sift does not track or store your location.
- Request install unknown apps (GitHub builds only): lets Sift open the Android package installer for an update you downloaded in the app. Android still asks you to confirm each install.
- Request ignore battery optimizations, package usage stats, legacy storage access on Android 9 and older, and query/all package access: used for reliable background filtering, app management, and firewall features.

**Android TV**

- Internet, network state, foreground service, notifications, boot completed, and package access for the same filtering, firewall, update, and app-management features.

**Windows**

- Sift requests administrator permission so it can run its local DNS engine, configure the Windows service, system DNS, firewall rules, VPN adapters, and the Windows system proxy when you enable those features.
- The optional Sift Protection Service runs with Windows service permissions to keep protection active after boot. It applies only the configuration you set in Sift.
- When you connect to a proxy-protocol server, Sift saves your current Windows system proxy setting, sets the local Sift proxy as the system proxy, and restores the saved setting when you disconnect. Apps that do not use the Windows system proxy are not tunneled through that proxy.

## Network requests

Sift connects to the internet only for features you use or enable:

- Downloading and updating filter lists from the URLs in the filter catalog and custom lists you add. Only the filter source sees the request.
- Updating GeoIP data, browser rules, and app updates from the Sift update website, GitHub, or configured update/channel sources.
- Fetching public VPN and proxy catalogs and configs. These include VPN Gate, PublicVPNList, ProxyFreeOnly, public proxy subscription feeds, public OpenVPN/WireGuard config lists on GitHub, and X4BNet VPN IP ranges. When you connect to a VPN or proxy server, your traffic goes to that selected server, not to Sift.
- Opening links you choose in the About or support screens (GitHub, website, license, privacy policy, email).
- Optional crash reporting described below.
- Optional Sentry crash reporting only if the build was configured with a Sentry DSN and you opt in.

Sift does not send your DNS query history, browsing history, installed app list, or custom rules to any Sift analytics server. Sift has no analytics server of its own.

## Anonymous crash reporting (opt-in)

Crash reporting is off unless you turn it on. When it is enabled and Sift crashes:

- Sift creates a crash report with the app version, Android/Windows version, device model, thread name, stack trace, and recent local diagnostic logs.
- If this build has a configured GitHub issue token, Sift automatically creates an anonymous issue in the GitHub repository `yashiscool123/Sift` with that report.
- If no token is configured (or uploading fails), the report stays on your device in the app's private `crash_reports` (Android) or `crashes` (Windows) folder.
- If the build is configured with a Sentry DSN, the report is also sent to that Sentry project.

You can turn crash reporting off at any time in Settings. Turning it off removes Sift's crash handler. Do not include personal information in reports you send manually.

## VPN and proxy servers

Sift includes a catalog of public VPN Gate servers and other public VPN/proxy sources. It can import public OpenVPN `.ovpn` and WireGuard `.conf` files from third-party GitHub lists, and lets you add your own proxy, WireGuard, OpenVPN, or other supported profiles. When you connect to a VPN or proxy server, all data you send and receive through that connection (browsing activity, IP address, DNS queries and other traffic not blocked by Sift) is shared with that server and its operator; the app shows this disclaimer on the VPN screen. On Windows, proxy-protocol connections use the Windows system proxy, so only apps that follow the system proxy use that connection. Traffic sent through a selected server is handled by that third party under its own privacy and logging policy. Review the server operator's policy before connecting. Proxy/VPN credentials you enter are kept on your device and are excluded from crash reports.

## Updates

Sift for Windows and GitHub builds of Sift for Android ask the Sift website at `https://sift-updates.vercel.app` for release information. The request includes the app version and does not include personal data. The website reads Sift release data from GitHub. Play Store builds also ask the same website for remote update settings.

When an update is available, Windows and GitHub Android builds download the update file and verify its hash or signature before installing it. On Windows, the installer runs silently with your approval and Sift restarts after install. On Android, the system package installer asks you to confirm the install. Play Store builds use Google Play's update flow. You can turn off automatic app updates in Settings and check for updates manually.

## Children

Sift is not directed at children and does not knowingly collect personal information from anyone.

## Changes to this policy

This policy may be updated when features change. The current version is kept on the Sift website at `https://sift-updates.vercel.app/privacy.html` and in the Sift repository at `PrivacyPolicy.md`. Continued use after an update means you accept the updated policy.

## Contact

Questions about privacy: [yashiscool@gmail.com](mailto:yashiscool@gmail.com)

Source code: https://github.com/yashiscool123/Sift

Website: https://sift-updates.vercel.app
