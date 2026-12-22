#!/bin/bash
# Syncs publish/windows/x64 from GitHub `win-*` release assets.
# Usage: ./scripts/sync-windows-publish.sh [win-tag ...]
# With no tags it syncs the newest win-* release.
set -euo pipefail

cd "$(dirname "$0")/.."

case "${1:-}" in
    -h|--help)
        echo "Usage: $0 [win-tag ...]"
        echo "Downloads SiftSetup-<version>.exe, Sift-Windows-<version>.zip and windows-update.json"
        echo "from the GitHub release into publish/windows/x64 and unpacks the app folder."
        echo "With no tags it syncs the newest win-* release."
        exit 0
        ;;
esac

repo="${SIFT_REPO:-yashiscool123/Sift}"
api="https://api.github.com/repos/$repo"
root="publish/windows/x64"

api_get() {
    if [ -n "${GITHUB_TOKEN:-}" ]; then
        curl -fsSL -H "Authorization: Bearer $GITHUB_TOKEN" "$1"
    else
        curl -fsSL "$1"
    fi
}

latest_tag=$(api_get "$api/releases?per_page=100" \
    | grep -o '"tag_name": *"win-[^"]*"' \
    | head -1 \
    | sed 's/.*"\(win-[^"]*\)"/\1/' || true)

tags=("$@")
if [ "${#tags[@]}" -eq 0 ]; then
    if [ -z "$latest_tag" ]; then
        echo "No win-* GitHub release found. Pass a tag, for example: $0 win-0.4.0" >&2
        exit 1
    fi
    tags=("$latest_tag")
fi

mkdir -p "$root"
for tag in "${tags[@]}"; do
    case "$tag" in
        win-*) ;;
        *) echo "Tag must start with win-: $tag" >&2; exit 1 ;;
    esac

    version="${tag#win-}"
    base="https://github.com/$repo/releases/download/$tag"
    installer="SiftSetup-$version.exe"
    zip="Sift-Windows-$version.zip"
    feed_tmp=$(mktemp)
    trap 'rm -f "$feed_tmp" "$root/$installer.part" "$root/$zip.part"' EXIT

    echo "Syncing $tag..."
    curl -fsSL --retry 3 -o "$root/$installer.part" "$base/$installer"
    curl -fsSL --retry 3 -o "$root/$zip.part" "$base/$zip"
    curl -fsSL --retry 3 -o "$feed_tmp" "$base/windows-update.json"
    mv "$root/$installer.part" "$root/$installer"
    mv "$root/$zip.part" "$root/$zip"

    # Pick the feed entry that matches this release tag and installer file.
    expected=$(awk -v tag="$tag" -v installer="$installer" '
        function getval(block, key,    re, m) {
            re = "\"" key "\"[ \t\r\n]*:[ \t\r\n]*\"[^\"]*\""
            if (!match(block, re)) return ""
            m = substr(block, RSTART, RLENGTH)
            sub("^[^\"]*\"[^\"]*\"[ \t\r\n]*:[ \t\r\n]*\"", "", m)
            sub("\"$", "", m)
            return m
        }
        function hash_of(block,    v) {
            if (getval(block, "tag") != tag || getval(block, "installerName") != installer) return ""
            v = getval(block, "sha256")
            if (length(v) == 64 && v ~ /^[0-9a-f]+$/) return v
            return ""
        }
        { text = text $0 "\n" }
        END {
            n = length(text)
            cpos = index(text, "\"channels\"")
            if (cpos > 0) {
                i = cpos + index(substr(text, cpos), "{") - 1
                depth = 0
                start = 0
                for (; i <= n; i++) {
                    c = substr(text, i, 1)
                    if (c == "{") {
                        depth++
                        if (depth == 2) start = i
                    } else if (c == "}") {
                        if (depth == 2 && start > 0) {
                            v = hash_of(substr(text, start, i - start + 1))
                            if (v != "") { print v; exit }
                        }
                        depth--
                        if (depth == 0) break
                    }
                }
            } else {
                v = hash_of(text)
                if (v != "") print v
            }
        }' "$feed_tmp" || true)
    if [ -z "$expected" ]; then
        echo "No windows-update.json entry matches tag $tag and installer $installer" >&2
        exit 1
    fi
    actual=$(sha256sum "$root/$installer" | awk '{print $1}')
    if [ "$expected" != "$actual" ]; then
        echo "SHA-256 mismatch for $installer: feed has $expected, file has $actual" >&2
        exit 1
    fi

    rm -rf "$root/Sift-Windows-$version"
    unzip -q -o "$root/$zip" -d "$root/"
    if [ ! -d "$root/Sift-Windows-$version" ]; then
        echo "Zip $zip did not contain Sift-Windows-$version/" >&2
        exit 1
    fi

    if [ "$tag" = "$latest_tag" ]; then
        mv "$feed_tmp" "$root/windows-update.json"
    elif [ -z "$latest_tag" ]; then
        echo "Could not read the newest win-* release; windows-update.json was not changed." >&2
    fi
    rm -f "$feed_tmp"
    trap - EXIT
    echo "Synced $tag to $root"
done
