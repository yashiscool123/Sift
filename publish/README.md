# Sift published builds

This folder holds the local release files. Git tracks only this README; the binaries are ignored.

## Layout

```text
publish/
├─ android/
│  ├─ phone/      phone APKs (github, fdroid, store) and app-store-release.aab
│  ├─ tv/         Android TV APKs (github, fdroid, store) and blockadstv-store-release.aab
│  └─ tunnel/     tunnel.aar, the Go tunnel library used by both Android apps
└─ windows/
   └─ x64/        SiftSetup-0.2.0.exe, Sift-Windows-0.2.0.zip,
                  Sift-Windows-0.2.0/ (app files with their dependencies) and windows-update.json
```

## Signing

All APK and installer files in this folder are signed. The build stops when signing is not possible.

- **Android release builds**: need `key.properties` and the keystore it names (`release.jks`). Both files stay local and are not committed. A release build fails when they are missing.
- **Android debug builds**: signed with the local Android debug key.
- **Windows installer and app files**: `scripts/build-installer.ps1` calls `scripts/sign.ps1` and fails when no certificate is found. Set `SIFT_SIGN_CERT` and `SIFT_CERT_PASSWORD` to a trusted code-signing certificate for public releases. For local builds, `signing\sift-codesign.pfx` is a self-signed certificate made by `build\new-codesign-cert.ps1`. Windows does not trust a self-signed certificate, so SmartScreen still warns on first run.

## Rebuild

```powershell
# Android release APKs (signed with key.properties + release.jks)
./gradlew :app:assembleGithubRelease :app:assembleFdroidRelease `
          :blockadstv:assembleGithubRelease :blockadstv:assembleFdroidRelease

# Store bundles, in a separate Gradle run
./gradlew --no-build-cache :app:bundleStoreRelease :blockadstv:bundleStoreRelease

# Copy Android files into publish/android (phone, tv, tunnel)
./scripts/publish-android.sh

# Windows app files, installer, zip and update feed entry
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-installer.ps1 -Version 0.2.0 -Channel stable -Tag win-0.2.0
```
