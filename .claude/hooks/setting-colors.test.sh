#!/usr/bin/env bash
# Each color box in SettingWindow must open the picker for its own color.
# Two boxes once shared the handlers of players 1 and 2, and no unit test can reach the window.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT

check_colors() {
  python3 -I - "$1" <<'PYTHON'
import pathlib
import re
import sys
import xml.etree.ElementTree as ET

root = pathlib.Path(sys.argv[1])
xaml = ET.parse(root / "SettingWindow.xaml").getroot()
code = (root / "SettingWindow.xaml.cs").read_text(encoding="utf-8-sig")
name_key = "{http://schemas.microsoft.com/winfx/2006/xaml}Name"
handlers = {
    node.attrib[name_key]: node.attrib.get("MouseLeftButtonDown", "")
    for node in xaml.iter()
    if node.attrib.get(name_key, "").startswith("pictureBox")
}
expected = {f"pictureBoxPlayerColor{n}" for n in range(1, 5)} | {"pictureBoxBackGroundColor", "pictureBoxBorderColor"}
if set(handlers) != expected:
    raise SystemExit(f"FAIL: color boxes: {sorted(handlers)}")
for box, handler in sorted(handlers.items()):
    if handler != f"{box}_MouseLeftButtonDown":
        raise SystemExit(f"FAIL: {box} calls {handler}")
    body = re.search(rf"private void {handler}\(.*?\n\t\t\}}", code, re.S)
    if not body:
        raise SystemExit(f"FAIL: {handler} is not defined")
    # The first use reads the current color, the second stores the chosen one.
    used = re.findall(r"(pictureBox\w+)\.Background", body.group(0))
    if used != [box, box]:
        raise SystemExit(f"FAIL: {handler} uses {used}")
PYTHON
}

check_colors "$ROOT/Reversi4ColorWpf"

expect_refused() {
  if check_colors "$TMP" >"$TMP/out" 2>&1; then echo "FAIL: accepted, expected: $1"; exit 1; fi
  grep -Fxq "$1" "$TMP/out" || { echo "FAIL: wrong reason, expected: $1"; cat "$TMP/out"; exit 1; }
}
copy() { cp "$ROOT/Reversi4ColorWpf/SettingWindow.xaml" "$ROOT/Reversi4ColorWpf/SettingWindow.xaml.cs" "$TMP/"; }
copy
sed -i 's/"pictureBoxPlayerColor3_MouseLeftButtonDown"/"pictureBoxPlayerColor1_MouseLeftButtonDown"/' "$TMP/SettingWindow.xaml"
expect_refused 'FAIL: pictureBoxPlayerColor3 calls pictureBoxPlayerColor1_MouseLeftButtonDown'
copy
sed -i 's/pictureBoxPlayerColor4\.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(cd\./pictureBoxPlayerColor2.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(cd./' "$TMP/SettingWindow.xaml.cs"
expect_refused "FAIL: pictureBoxPlayerColor4_MouseLeftButtonDown uses ['pictureBoxPlayerColor4', 'pictureBoxPlayerColor2']"
echo 'setting colors: ok'
