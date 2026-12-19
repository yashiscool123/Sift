#!/usr/bin/env python3
"""Small ADB UI helper for the emulator walkthrough."""
import re
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path

ADB = r"C:\Users\yashp\AppData\Local\Android\Sdk\platform-tools\adb.exe"


def adb(*args, capture=False):
    result = subprocess.run([ADB, *args], capture_output=capture, text=not capture)
    if result.returncode != 0 and not capture:
        raise SystemExit(result.stderr or result.stdout)
    return result


def dump_tree():
    adb("shell", "uiautomator", "dump", "/sdcard/window_dump.xml")
    xml = adb("exec-out", "cat", "/sdcard/window_dump.xml", capture=True).stdout
    return ET.fromstring(xml)


def bounds(node):
    match = re.match(r"\[(\d+),(\d+)\]\[(\d+),(\d+)\]", node.attrib.get("bounds", ""))
    if not match:
        return None
    x1, y1, x2, y2 = map(int, match.groups())
    return x1, y1, x2, y2


def find_nodes(root, query, attr):
    query = query.lower()
    matches = []
    for node in root.iter("node"):
        value = node.attrib.get(attr, "")
        if query in value.lower():
            matches.append(node)
    return matches


def cmd_ui(args):
    root = dump_tree()
    for node in root.iter("node"):
        text = node.attrib.get("text", "")
        desc = node.attrib.get("content-desc", "")
        resource = node.attrib.get("resource-id", "")
        clickable = node.attrib.get("clickable", "false")
        if text or desc or clickable == "true":
            b = bounds(node)
            if not b:
                continue
            label = text or desc or resource.split("/")[-1]
            print(f"{b[0]},{b[1]},{b[2]},{b[3]} click={clickable} text={label!r} desc={desc!r}")


def cmd_shot(args):
    name = args[0]
    out = Path("documentation/screenshots") / (name if name.endswith(".png") else name + ".png")
    out.parent.mkdir(parents=True, exist_ok=True)
    with out.open("wb") as f:
        result = subprocess.run([ADB, "exec-out", "screencap", "-p"], stdout=f)
        if result.returncode != 0:
            raise SystemExit("screenshot failed")
    print(out)


def cmd_tap(args):
    if len(args) == 2 and args[0].isdigit() and args[1].isdigit():
        x, y = args
    else:
        query, attr = args
        root = dump_tree()
        nodes = find_nodes(root, query, attr)
        if not nodes:
            raise SystemExit(f"no node matches {query!r} in {attr}")
        b = bounds(nodes[0])
        x, y = (b[0] + b[2]) // 2, (b[1] + b[3]) // 2
    adb("shell", "input", "tap", str(x), str(y))
    print(f"tapped {x},{y}")


def cmd_swipe(args):
    adb("shell", "input", "swipe", *map(str, args))
    print("swiped")


def cmd_key(args):
    adb("shell", "input", "keyevent", *args)
    print("key", *args)


def cmd_type(args):
    text = args[0].replace(" ", "%s")
    adb("shell", "input", "text", text)
    print("typed", args[0])


def cmd_clear_text(args):
    # Select all and delete in the focused text field.
    adb("shell", "input", "keycombination", "113", "29")
    adb("shell", "input", "keyevent", "67")
    print("cleared text")


def main():
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    command, args = sys.argv[1], sys.argv[2:]
    commands = {
        "ui": cmd_ui,
        "shot": cmd_shot,
        "tap": cmd_tap,
        "tap-text": lambda a: cmd_tap([a[0], "text"]),
        "tap-desc": lambda a: cmd_tap([a[0], "content-desc"]),
        "swipe": cmd_swipe,
        "key": cmd_key,
        "type": cmd_type,
        "clear": cmd_clear_text,
    }
    commands[command](args)


if __name__ == "__main__":
    main()
