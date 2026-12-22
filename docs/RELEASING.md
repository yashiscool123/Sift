# Releasing

A release is one tag push: `.github/workflows/deploy.yml` builds, signs and
publishes every artifact, and creates the GitHub Release. This page documents
that path, the repository configuration it needs, and the manual procedure to
fall back on when the workflow cannot run.

## The automated path

```sh
git tag v9.0.0
git push origin v9.0.0
```

Tag prefixes select the channel:

| tag | release |
|---|---|
| `vX.Y.Z` | stable — GitHub Release marked `Latest`, F-Droid builds it |
| `beta-*`, `pre-*` | pre-release — hidden from `/releases/latest` and F-Droid |
| `nightly*` | pre-release, internal Play track |

`deploy.yml` then:

1. runs the unit tests and lint for the `store` and `github` flavors;
2. builds release APKs with `bundle exec fastlane build_release`
   (`:app` and `:blockadstv`, `github` flavor, arm64-v8a-A8, armeabi-v7a-A7 and universal);
3. copies each universal `github` APK to its legacy name
   (`app-universal-release.apk`, `blockadstv-universal-release.apk`) — installs
   up to 7.7.0 look for those names and go permanently update-less without them;
4. builds the `store` AABs;
5. uploads to Play only when `PLAY_STORE_KEY_BASE64` is set
   (`production` for `v*`, `beta` for `beta-*`/`pre-*`, `internal` otherwise);
6. creates or updates the GitHub Release and attaches the APKs, AABs and workflow
   `release-build` artifacts.

The APK set per module is `Sift_<version>_github-<abi>-release.apk` for
`arm64-v8a-A8`, `armeabi-v7a-A7` and `universal-all`; `blockadstv` mirrors it
with `SiftTV_`. Store-flavor APKs also carry the version: `Sift_<version>_store-<abi>-release.apk`
and `SiftTV_<version>_store-<abi>-release.apk`, for example
`Sift_9.0.0_store-universal-all-release.apk` and
`SiftTV_9.0.0_store-universal-all-release.apk`. The Google Store packages are
`app-store-release.aab` and `blockadstv-store-release.aab`.

## Published builds folder

The project root is `Sift/`. All local release outputs go under `publish/`, split by OS and platform. Old and new versions sit side by side, so the folder keeps a local record of each shipped release.

```text
publish/
├─ android/
│  ├─ phone/
│  │  ├─ Sift_8.9.0_github-arm64-v8a-A8-release.apk
│  │  ├─ Sift_8.9.0_github-armeabi-v7a-A7-release.apk
│  │  ├─ Sift_8.9.0_github-universal-all-release.apk
│  │  ├─ Sift_9.0.0_github-arm64-v8a-A8-release.apk
│  │  ├─ Sift_9.0.0_github-armeabi-v7a-A7-release.apk
│  │  ├─ Sift_9.0.0_github-universal-all-release.apk
│  │  ├─ app-store-release.aab            current phone Play bundle
│  │  ├─ app-8.9.0-store-release.aab      older phone bundle, version in the name
│  │  └─ app-universal-release.apk        legacy-named GitHub universal APK
│  ├─ tv/
│  │  ├─ SiftTV_8.9.0_github-arm64-v8a-A8-release.apk
│  │  ├─ SiftTV_8.9.0_github-armeabi-v7a-A7-release.apk
│  │  ├─ SiftTV_8.9.0_github-universal-all-release.apk
│  │  ├─ SiftTV_9.0.0_github-arm64-v8a-A8-release.apk
│  │  ├─ SiftTV_9.0.0_github-armeabi-v7a-A7-release.apk
│  │  ├─ SiftTV_9.0.0_github-universal-all-release.apk
│  │  ├─ blockadstv-store-release.aab     current TV Play bundle
│  │  ├─ blockadstv-8.9.0-store-release.aab  older TV bundle, version in the name
│  │  └─ blockadstv-universal-release.apk legacy-named GitHub universal APK
│  └─ tunnel/
│     └─ tunnel.aar
└─ windows/
   └─ x64/
      ├─ SiftSetup-0.3.0.exe
      ├─ Sift-Windows-0.3.0.zip
      ├─ Sift-Windows-0.3.0/             older app files with dependencies
      ├─ SiftSetup-0.4.0.exe             current installer
      ├─ Sift-Windows-0.4.0.zip
      ├─ Sift-Windows-0.4.0/             current app files with dependencies
      └─ windows-update.json             feed for the current stable version
```

How the names work:

- **Android APK names carry the version**: `Sift_<version>_github-<abi>-release.apk` for `arm64-v8a-A8`, `armeabi-v7a-A7` and `universal-all`; the TV module uses `SiftTV_` in place of `Sift_`. Each new release adds its files next to the older versions (for example `8.9.0` beside `9.0.0`). Store-flavor APKs keep the version in the name too: `Sift_<version>_store-<abi>-release.apk` and `SiftTV_<version>_store-<abi>-release.apk`, for example `Sift_9.0.0_store-universal-all-release.apk`.
- **Store bundles**: the current Play bundles keep the fixed names `app-store-release.aab` (phone) and `blockadstv-store-release.aab` (TV). When a new version replaces them, the older bundle is renamed with its version, for example `app-8.9.0-store-release.aab` and `blockadstv-8.9.0-store-release.aab`.
- **Legacy universal APKs**: `app-universal-release.apk` and `blockadstv-universal-release.apk` copy the universal `github` APK of the current version for installs up to 7.7.0 that still look for those names.
- **Windows**: each version has `SiftSetup-<version>.exe`, `Sift-Windows-<version>.zip` and the unpacked `Sift-Windows-<version>/` folder (app files with dependencies). Older versions stay next to the current one, for example `0.3.0` beside `0.4.0`. `windows-update.json` holds the feed entry for the current stable version.

Only `publish/README.md` is committed; the binaries are ignored by Git. Two scripts fill the folder:

- **Android**: `scripts/publish-android.sh` copies the current Android release APKs, AABs and `tunnel.aar` into `publish/android/` and stops when any APK is not signed.
- **Windows**: `scripts/sync-windows-publish.sh` downloads `SiftSetup-<version>.exe`, `Sift-Windows-<version>.zip` and `windows-update.json` from the GitHub `win-*` release assets into `publish/windows/x64/`:
  ```bash
  ./scripts/sync-windows-publish.sh                         # newest win-* release
  ./scripts/sync-windows-publish.sh win-0.3.0 win-0.4.0   # older and newer side by side
  ```
  For each tag the script checks the installer SHA-256 against the feed entry whose tag and installer name match that release, and stops when no entry matches or the hash differs. It unpacks the `Sift-Windows-<version>/` folder and updates `windows-update.json` only from the newest `win-*` release. Older version files stay in the folder. Set `GITHUB_TOKEN` for a higher GitHub API rate limit.

## Signing rules

Every APK and installer file must be signed.

- **Android release builds**: need `key.properties` and the keystore it names (default `release.jks`). Both stay local and are not committed. `:app` and `:blockadstv` stop the build when a release task runs without them. Debug builds use the local Android debug key.
- **Windows installer and app files**: `scripts/build-installer.ps1` calls `scripts/sign.ps1` for the installer and every `.exe`/`.dll` in the app folder, and stops when no certificate is found. Set `SIFT_SIGN_CERT` and `SIFT_CERT_PASSWORD` to a trusted code-signing certificate for public releases. For local builds it uses the self-signed `signing\sift-codesign.pfx` made by `scripts\new-codesign-cert.ps1` (not committed). Windows does not trust this certificate, so SmartScreen warns on first run.

## Windows desktop release

The tag workflow builds Android and Android TV artifacts. To publish Sift for Windows, run `scripts/build-installer.ps1` on Windows with Inno Setup 6 installed. The script reads `MyAppVersion` from `installer/sift.iss` (or use `-Version 0.4.0`), accepts `-Channel stable|beta|nightly` and `-Tag <tag>`, builds `SiftSetup-<version>.exe`, signs it and the app files, and writes `publish\windows\x64\` with the signed installer, the `Sift-Windows-<version>\` app folder, its zip and `windows-update.json`. It also writes the matching entry to the root `windows-update.json`. The feed entry includes the installer URL and its SHA-256 hash. The script replaces the files in `publish\windows\x64\`; older version files can stay beside the current one.

Use a `win-<version>` tag for Windows releases. The published Windows 0.4.0 installer uses the tag `win-0.4.0`, and the next Windows release uses the same `win-<version>` shape (for example `win-0.4.0`). A `v<version>` tag starts the Android tag workflow, which would add Android files to that release. The Windows installer for 0.4.0 was compiled with Inno Setup 6 and signed; the local build used the self-signed certificate, so Windows SmartScreen warns until a trusted certificate is set.

### Windows tag workflow

Pushing a `win-*` tag starts `.github/workflows/deploy-windows.yml`. The workflow runs on `windows-latest` and:

1. reads the version from the tag (for example `win-0.4.0` gives `0.4.0`) and stops on any other tag shape;
2. installs Go, .NET 10 and Inno Setup 6;
3. writes the code-signing certificate from the `SIFT_SIGN_CERT_BASE64` secret (password in `SIFT_CERT_PASSWORD`) to `signing\sift-codesign.pfx`; when the secret is not set it makes a self-signed certificate and warns;
4. runs `scripts/build-installer.ps1 -Version <version> -Channel stable -Tag <tag>`;
5. creates or updates the GitHub Release for the tag with `SiftSetup-<version>.exe`, `Sift-Windows-<version>.zip` and `windows-update.json`;
6. commits the updated `windows-update.json` to `main` when it changed.

So a Windows release is one tag push:

```sh
git tag win-0.4.0
git push origin win-0.4.0
```

To run the same steps by hand, run the script, upload the installer and zip with `gh release upload <tag> ... --clobber`, and commit `windows-update.json` to `main`. The Windows update checker reads `https://sift-updates.vercel.app/api/updates/windows` first, channel by channel (`stable`, `beta`, `nightly`), and falls back to the GitHub releases API when the feed is unavailable or has no entry for that channel. The Vercel site (`website/`) serves that endpoint from `windows-update.json` and the `win-*` GitHub Releases, and serves Android and Play Store update checks from `/api/updates/android` and `/api/updates/store`. Set `SIFT_UPDATE_FEED_URL` to test another feed URL. Check that the release asset name and tag in the feed match the uploaded asset; use the script output instead of editing the hash by hand.

## Sift website and update feeds

The `website/` folder is a Vercel application. It hosts the Sift homepage and the update endpoints. Import the repository in Vercel with root directory `website`; see [`website/README.md`](../website/README.md) for endpoint details and optional environment variables.

## Repository configuration

Settings → Secrets and variables → Actions. Nothing here is committed.

Secrets, all four required for a signed build:

| secret | value |
|---|---|
| `KEYSTORE_BASE64` | `base64 -w0 release.jks` |
| `STORE_PASSWORD` | `storePassword` from `key.properties` |
| `KEY_ALIAS` | `keyAlias` from `key.properties` |
| `KEY_PASSWORD` | `keyPassword` from `key.properties` |

Optional: `SENTRY_AUTH_TOKEN` (written to `sentry.properties`) and
`PLAY_STORE_KEY_BASE64` (Play upload; the step is skipped when unset, so a fork
without Play access still publishes GitHub assets).

For the Windows workflow (`deploy-windows.yml`), optional secrets:

| secret | value |
|---|---|
| `SIFT_SIGN_CERT_BASE64` | `base64 -w0 sift-codesign.pfx` — a trusted code-signing certificate |
| `SIFT_CERT_PASSWORD` | the certificate password |

When `SIFT_SIGN_CERT_BASE64` is unset, the workflow makes a self-signed certificate. The installer is signed, but Windows SmartScreen warns on first run.

Opt-in crash reports need a DSN this fork owns: `sentry.dsn` in
`local.properties`, `-Psentry.dsn`, or `SENTRY_DSN`. There is no default — a
build without one ships with crash reporting inert and never uses the upstream
project's Sentry org. View-hierarchy and screenshot attachment are off.

With `KEYSTORE_BASE64` empty, CI writes an empty `sift-release.jks`; Gradle
then enables the release signing config and fails on a corrupt keystore. A
missing secret therefore fails the build rather than silently publishing
unsigned APKs.

`TUNNEL_REPO` (a repository *variable*) points the build at the releases that
hold `tunnel.aar`. It is optional: `tunnel.repo` in `gradle.properties` takes
precedence, and a blank variable is treated as unset and falls through to the
upstream default. See [TUNNEL.md](TUNNEL.md).

## When the tag push does not start a run

On a **fork**, Actions are off until the owner enables them once from the
Actions tab ("I understand my workflows, go ahead and enable them"). Until then
the repository has workflows in state `active` and
`GET /repos/{owner}/{repo}/actions/permissions` already reports
`enabled: true`, yet no run is created for any push — the trigger, not the
runner, is what is missing. A manual dispatch still works in that state.

Toggling the permission off and on rebinds the trigger without a browser, which
is what unblocked this fork:

```sh
gh api -X PUT "repos/<owner>/<repo>/actions/permissions" -F enabled=false
sleep 5
gh api -X PUT "repos/<owner>/<repo>/actions/permissions" -F enabled=true
```

The next push then creates its run; nothing else needs to change.

Diagnose with:

```sh
gh api "repos/<owner>/<repo>/actions/workflows" \
  --jq '.workflows[] | "\(.name)\t\(.path)\t\(.state)"'
gh api "repos/<owner>/<repo>/actions/runs?event=push" --jq .total_count
gh workflow run update_tunnel.yml --repo <owner>/<repo> --ref main   # runner check
```

Once Actions is enabled, re-push the tag to trigger the build:

```sh
git tag -d v9.0.0
git push origin :refs/tags/v9.0.0
git tag v9.0.0
git push origin v9.0.0
```

The workflow creates the release if it is missing and overwrites assets of the
same name, so re-running it after a manual upload is safe.

## Manual procedure

Use this when the tag push cannot be made to run the workflow. The examples
use 9.0.0.

```sh
# 1. APKs. Task names containing "bundle" flip isBuildingBundle at
#    configuration time and disable the per-ABI splits, so this runs alone.
./gradlew :app:assembleGithubRelease :blockadstv:assembleGithubRelease

# 2. Store bundles, in a separate invocation for the same reason.
./gradlew :app:bundleStoreRelease :blockadstv:bundleStoreRelease
```

Signing comes from `key.properties` + `release.jks` in the repository root (both
gitignored). Release tasks stop with an error when these files are missing, so
no unsigned APK is built. Debug builds use the Android debug key.

Then add the legacy-named universal APKs, exactly as `deploy.yml` does:

```sh
cp app/build/outputs/apk/github/release/Sift_*_github-universal-all-release.apk \
   app/build/outputs/apk/github/release/app-universal-release.apk
cp blockadstv/build/outputs/apk/github/release/SiftTV_*_github-universal-all-release.apk \
   blockadstv/build/outputs/apk/github/release/blockadstv-universal-release.apk
```

Create the release and upload everything:

```sh
gh release create v9.0.0 --repo <owner>/<repo> --title 9.0.0 \
  --notes-file release-notes.md
gh release upload v9.0.0 --repo <owner>/<repo> --clobber \
  app/build/outputs/apk/github/release/*.apk \
  blockadstv/build/outputs/apk/github/release/*.apk \
  app/build/outputs/bundle/storeRelease/*.aab \
  blockadstv/build/outputs/bundle/storeRelease/*.aab
```

Pre-releases need `--prerelease`; a `v*` tag must not have it, or it will not be
`Latest`.

Verify before announcing:

```sh
unzip -p app/build/outputs/apk/github/release/*universal*.apk META-INF/com/android/build/gradle/app-metadata.properties
unzip -l app/build/outputs/apk/github/release/Sift_*_github-arm64-v8a-A8-release.apk | grep libgojni
```

The first prints `versionCode`/`versionName`; the second confirms the packaged
`libgojni.so` size matches the pinned `tunnel.aar`. Finally check that the
release is the repository's latest:

```sh
curl -s "https://api.github.com/repos/<owner>/<repo>/releases/latest" | grep tag_name
```

## Changelogs

`fastlane/metadata/android/en-US/changelogs/<versionCode>.txt` for each module,
under 500 characters (the Play limit), no issue references, no translation-only
entries.
