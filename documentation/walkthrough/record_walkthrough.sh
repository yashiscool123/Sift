#!/usr/bin/env bash
# Records the BlockAds emulator walkthrough and writes timestamp log.
set -u
export MSYS2_ARG_CONV_EXCL='*'
ADB="${ADB:-/c/Users/yashp/AppData/Local/Android/Sdk/platform-tools/adb.exe}"
OUT_DIR="documentation/walkthrough"
LOG="$OUT_DIR/walkthrough_timestamps.txt"
REMOTE="/sdcard/blockads_walkthrough.mp4"

mkdir -p "$OUT_DIR"
: > "$LOG"
"$ADB" shell rm -f "$REMOTE"

"$ADB" shell screenrecord --size 720x1560 --bit-rate 3000000 --time-limit 165 "$REMOTE" &
REC_PID=$!
sleep 1
SECONDS=0
mark() { printf '%02d:%02d %s\n' $((SECONDS / 60)) $((SECONDS % 60)) "$1" >> "$LOG"; }

sleep 2; mark "Home - Protected (Firewall badge, Local VPN, stats cards)"
"$ADB" shell input tap 739 224; sleep 5; mark "Statistics - Overview cards and activity chart"
"$ADB" shell input swipe 540 1800 540 600 500; sleep 5; mark "Statistics - scrolled: Traffic Destinations and Reasons for Blocking"
"$ADB" shell input keyevent 4; sleep 2
"$ADB" shell input tap 871 224; sleep 5; mark "Logs - All/Blocked/Allowed tabs, filters, request list"
"$ADB" shell input tap 500 700; sleep 4; mark "Logs - request detail bottom sheet"
"$ADB" shell input keyevent 4; sleep 2
"$ADB" shell input keyevent 4; sleep 2
"$ADB" shell input tap 320 2100; sleep 4; mark "Filter Setup - filter cards, stars, toggles"
"$ADB" shell input tap 500 600; sleep 5; mark "EasyPrivacy - filter detail and rule breakdown"
"$ADB" shell input keyevent 4; sleep 2
"$ADB" shell input tap 540 2100; sleep 4; mark "Firewall - enabled, System Apps list"
"$ADB" shell input tap 200 570; sleep 3; mark "Firewall - User Apps tab"
"$ADB" shell input tap 500 870; sleep 5; mark "Firewall - app rule configuration bottom sheet"
"$ADB" shell input keyevent 4; sleep 2
"$ADB" shell input tap 760 2100; sleep 4; mark "Domain Rules - Whitelist empty state"
"$ADB" shell input tap 540 450; sleep 3; mark "Domain Rules - Blocklist tab empty state"
"$ADB" shell input tap 180 450; sleep 1
"$ADB" shell input tap 475 227; sleep 5; mark "Domain Rules - Quick Rule Presets sheet"
"$ADB" shell input keyevent 4; sleep 2
"$ADB" shell input tap 739 227; sleep 5; mark "Domain Rules - Rule Types and Syntax Guide"
"$ADB" shell input keyevent 4; sleep 2
"$ADB" shell input tap 950 1860; sleep 4; mark "Add Domain - Filter Rule form"
"$ADB" shell input tap 500 1015; sleep 1
"$ADB" shell input text 'ads.example.com'; sleep 1
"$ADB" shell input keyevent 4; sleep 2
"$ADB" shell input tap 180 1285; sleep 4; mark "Add Domain - test domain typed, REJECT policy, rule preview updated"
"$ADB" shell input tap 125 240; sleep 2; mark "Add Domain - cancelled"
"$ADB" shell input tap 100 2100; sleep 4; mark "Home - protected state"
"$ADB" shell input tap 607 224; sleep 7; mark "In-app Browser - m.youtube.com with bottom toolbar"
"$ADB" shell input keyevent 4; sleep 2
"$ADB" shell input tap 1003 224; sleep 4; mark "Home - dashboard edit mode (Remove controls, OK)"
"$ADB" shell input tap 989 224; sleep 2
"$ADB" shell input tap 980 2100; sleep 4; mark "Settings - Protection section"
"$ADB" shell input tap 540 1128; sleep 6; mark "ML Domain Classifier - stats, toggle, pause, exceptions"
"$ADB" shell input tap 190 1520; sleep 4; mark "ML Domain Classifier - paused 15 min state"
"$ADB" shell input tap 900 1581; sleep 3; mark "ML Domain Classifier - resumed"
"$ADB" shell input keyevent 4; sleep 2
"$ADB" shell input swipe 540 1800 540 500 350; sleep 1
"$ADB" shell input swipe 540 1800 540 500 350; sleep 1
"$ADB" shell input swipe 540 1800 540 500 350; sleep 1
"$ADB" shell input tap 540 1070; sleep 5; mark "Theme & Colors - theme options and accent colors"
"$ADB" shell input keyevent 4; sleep 2
"$ADB" shell input tap 100 2100; sleep 3; mark "Home - end of walkthrough"

wait "$REC_PID"
"$ADB" pull "$REMOTE" "$OUT_DIR/blockads_walkthrough.mp4"
echo "DONE"
