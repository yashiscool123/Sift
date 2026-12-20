#!/bin/bash
# Copies signed Android release files into publish/android/{phone,tv,tunnel}
# and stops when any APK is not signed.
set -euo pipefail

cd "$(dirname "$0")/.."

sdk="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-}}"
if [ -z "$sdk" ] && [ -f local.properties ]; then
    sdk=$(sed -n 's/^sdk.dir=//p' local.properties | sed 's/\\:/:/g; s/\\\\/\//g')
fi
apksigner=""
if [ -n "$sdk" ] && [ -d "$sdk/build-tools" ]; then
    ver=$(ls "$sdk/build-tools" | sort -V | tail -1)
    for name in apksigner.bat apksigner; do
        if [ -f "$sdk/build-tools/$ver/$name" ]; then apksigner="$sdk/build-tools/$ver/$name"; break; fi
    done
fi
if [ -z "$apksigner" ]; then
    echo "apksigner was not found. Set ANDROID_HOME or sdk.dir in local.properties." >&2
    exit 1
fi

phone="publish/android/phone"
tv="publish/android/tv"
lib="publish/android/tunnel"
rm -rf "$phone" "$tv" "$lib"
mkdir -p "$phone" "$tv" "$lib"

shopt -s nullglob
for flavor in github fdroid; do
    files=(app/build/outputs/apk/$flavor/release/Sift_*release.apk)
    [ "${#files[@]}" -gt 0 ] || { echo "Missing phone $flavor release APKs" >&2; exit 1; }
    cp "${files[@]}" "$phone/"
    files=(blockadstv/build/outputs/apk/$flavor/release/SiftTV_*release.apk)
    [ "${#files[@]}" -gt 0 ] || { echo "Missing TV $flavor release APKs" >&2; exit 1; }
    cp "${files[@]}" "$tv/"
done
cp app/build/outputs/bundle/storeRelease/*.aab "$phone/"
cp blockadstv/build/outputs/bundle/storeRelease/*.aab "$tv/"
if [ -f build/tunnel/tunnel.aar ]; then
    cp build/tunnel/tunnel.aar "$lib/"
fi

verify() {
    local apk
    for apk in "$@"; do
        if ! "$apksigner" verify --print-certs "$apk" >/dev/null 2>&1; then
            echo "Unsigned or invalid APK signature: $apk" >&2
            exit 1
        fi
        echo "signed  $apk"
    done
}

verify "$phone"/*.apk "$tv"/*.apk
echo "Published Android files to $phone and $tv"
