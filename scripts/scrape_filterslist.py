#!/usr/bin/env python3
"""Build the shared filter list catalog from filterslist.com and the Android presets.

The FilterLists API (https://api.filterlists.com) backs filterslist.com. The script
downloads the full directory, resolves each list's primary view URL, merges the
Android bundled presets so no Android list is missing, and writes
shared-data/filter_catalog.json for both apps.
"""
from __future__ import annotations

import json
import pathlib
import sys
import urllib.request
from concurrent.futures import ThreadPoolExecutor

API = "https://api.filterlists.com"
ANDROID_PRESET = pathlib.Path("app/src/main/assets/preset/default_filters.json")
OUTPUT = pathlib.Path("shared-data/filter_catalog.json")
WORKERS = 16

TAG_CATEGORY = {
    "ads": "Ad Blocking",
    "privacy": "Privacy",
    "malware": "Security",
    "phishing": "Security",
    "security": "Security",
    "crypto": "Security",
    "scam": "Security",
    "fraud": "Security",
    "social": "Social",
    "annoyances": "Annoyances",
    "cookies": "Annoyances",
    "politics": "Privacy",
    "regional": "Regional",
    "ads-and-tracking": "Privacy",
}


def fetch_json(url: str, timeout: int = 30):
    req = urllib.request.Request(url, headers={"User-Agent": "Sift-Catalog/1.0", "Accept": "application/json"})
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return json.loads(resp.read().decode("utf-8-sig"))


def category_for(tag_names: set[str], name: str, description: str) -> str:
    for tag in ("malware", "phishing", "crypto", "scam", "fraud"):
        if tag in tag_names:
            return "Security"
    if "ads" in tag_names:
        return "Ad Blocking"
    if "privacy" in tag_names:
        return "Privacy"
    if "social" in tag_names:
        return "Social"
    if "annoyances" in tag_names or "cookies" in tag_names:
        return "Annoyances"
    text = f"{name} {description}".lower()
    if any(term in text for term in ("malware", "phishing", "security", "scam", "crypto")):
        return "Security"
    if "language" in tag_names or "regional" in tag_names:
        return "Regional"
    return "Other"


def primary_urls(detail: dict) -> list[str]:
    views = detail.get("viewUrls") or []
    parsed = []
    for view in views:
        url = (view.get("url") or "").strip()
        if url.startswith("http://") or url.startswith("https://"):
            parsed.append((int(view.get("segmentNumber") or 1), int(view.get("primariness") or 99), url))
    if not parsed:
        return []
    parsed.sort(key=lambda item: (item[0], item[1]))
    ordered: list[str] = []
    for segment, _, url in parsed:
        if url not in ordered:
            ordered.append(url)
    # Keep the primary source plus one mirror at most.
    return ordered[:2]


def fetch_detail(entry: dict) -> dict | None:
    try:
        detail = fetch_json(f"{API}/lists/{entry['id']}")
    except Exception:
        return None
    urls = primary_urls(detail)
    if not urls:
        return None
    tags = set(entry.get("tags") or [])
    return {
        "id": f"filterlists:{entry['id']}",
        "name": entry["name"].strip(),
        "description": (entry.get("description") or "").strip(),
        "category": category_for(tags, entry["name"], entry.get("description") or ""),
        "urls": urls,
        "homeUrl": detail.get("homeUrl") or "",
        "source": "filterslist.com",
        "detailUrl": f"https://filterlists.com/lists/{entry['id']}",
        "tags": sorted(tags),
    }


def android_entries() -> list[dict]:
    if not ANDROID_PRESET.exists():
        return []
    raw = json.loads(ANDROID_PRESET.read_text(encoding="utf-8-sig"))
    out = []
    for item in raw:
        urls = []
        for key in ("originalUrl", "downloadUrl"):
            url = (item.get(key) or "").strip()
            if url.startswith(("http://", "https://")) and url not in urls:
                urls.append(url)
        if not urls:
            continue
        category = {
            "ads": "Ad Blocking",
            "privacy": "Privacy",
            "security": "Security",
            "social": "Social",
            "annoyances": "Annoyances",
            "regional": "Regional",
        }.get((item.get("category") or "").lower(), "Other")
        out.append({
            "id": f"android:{item.get('id') or item['name']}",
            "name": item["name"].strip(),
            "description": (item.get("description") or "").strip(),
            "category": category,
            "urls": urls,
            "homeUrl": "",
            "source": "android",
            "detailUrl": "",
            "tags": [item.get("category") or "other"],
            "ruleCount": item.get("ruleCount") or 0,
        })
    return out


def main() -> int:
    lists = fetch_json(f"{API}/lists")
    print(f"FilterLists directory: {len(lists)} lists", flush=True)
    details: list[dict] = []
    with ThreadPoolExecutor(max_workers=WORKERS) as pool:
        for idx, result in enumerate(pool.map(fetch_detail, lists), start=1):
            if result is not None:
                details.append(result)
            if idx % 250 == 0:
                print(f"  resolved {idx}/{len(lists)}", flush=True)
    print(f"FilterLists with URLs: {len(details)}", flush=True)

    android = android_entries()
    by_name = {item["name"].lower(): item for item in details}
    merged = list(details)
    added = 0
    for item in android:
        key = item["name"].lower()
        if key in by_name:
            existing = by_name[key]
            for url in item["urls"]:
                if url not in existing["urls"]:
                    existing["urls"].append(url)
            existing["androidId"] = item["id"].removeprefix("android:")
            existing["ruleCount"] = item.get("ruleCount", existing.get("ruleCount", 0))
        else:
            merged.append(item)
            by_name[key] = item
            added += 1
    merged.sort(key=lambda item: item["name"].lower())

    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT.write_text(json.dumps(merged, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"Wrote {len(merged)} lists ({len(android)} Android, {added} added) -> {OUTPUT}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
