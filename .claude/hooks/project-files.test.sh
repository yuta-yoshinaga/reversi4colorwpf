#!/usr/bin/env bash
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT

check_project_files() {
  python3 -I - "$1" <<'PYTHON'
import pathlib
import subprocess
import sys
import xml.etree.ElementTree as ET

root = pathlib.Path(sys.argv[1])
project = root / "Reversi4ColorWpf/Reversi4ColorWpf.csproj"
try:
    xml = ET.parse(project).getroot()
except (OSError, ET.ParseError) as exc:
    raise SystemExit(f"FAIL: cannot read project: {exc}")
# The kind of file that each item type is for, so that a file under a wrong type is refused.
suffixes = {"Compile": ".cs", "Page": ".xaml", "ApplicationDefinition": ".xaml", "EmbeddedResource": ".resx"}
registered = set()
for node in xml.iter():
    suffix = suffixes.get(node.tag.rsplit("}", 1)[-1])
    if suffix is None:
        continue
    include = node.attrib.get("Include", "").replace("/", "\\")
    if include:
        registered.add((suffix, include))
result = subprocess.run(
    ["git", "-C", str(root), "ls-files", "-co", "--exclude-standard", "--", "Reversi4ColorWpf"],
    check=True, capture_output=True, text=True,
)
actual = {
    (suffix, line.removeprefix("Reversi4ColorWpf/").replace("/", "\\"))
    for line in result.stdout.splitlines()
    if (suffix := pathlib.PurePosixPath(line).suffix.lower()) in suffixes.values()
}
missing = sorted(path for _, path in actual - registered)
extra = sorted(path for _, path in registered - actual)
if missing or extra:
    if missing:
        print("FAIL: project files missing from csproj: " + ", ".join(missing))
    if extra:
        print("FAIL: csproj entries without project files: " + ", ".join(extra))
    raise SystemExit(1)
PYTHON
}

check_project_files "$ROOT"
mkdir -p "$TMP/Reversi4ColorWpf/Model"
git -C "$TMP" init -q
cat >"$TMP/Reversi4ColorWpf/Reversi4ColorWpf.csproj" <<'XML'
<Project><ItemGroup><Compile Include="Model\A.cs" /><Page Include="Main.xaml" /><ApplicationDefinition Include="App.xaml" /><EmbeddedResource Include="Main.resx" /></ItemGroup></Project>
XML
printf 'class A {}\n' >"$TMP/Reversi4ColorWpf/Model/A.cs"
printf '<Window />\n' >"$TMP/Reversi4ColorWpf/Main.xaml"
printf '<Application />\n' >"$TMP/Reversi4ColorWpf/App.xaml"
printf '<root />\n' >"$TMP/Reversi4ColorWpf/Main.resx"
cp "$TMP/Reversi4ColorWpf/Reversi4ColorWpf.csproj" "$TMP/baseline.csproj"
git -C "$TMP" add .
check_project_files "$TMP" || { echo 'FAIL: a matching project was refused'; exit 1; }

expect_refused() {
  if check_project_files "$TMP" >"$TMP/out" 2>&1; then echo "FAIL: accepted, expected: $1"; exit 1; fi
  grep -Fxq "$1" "$TMP/out" || { echo "FAIL: wrong reason, expected: $1"; cat "$TMP/out"; exit 1; }
}
printf 'class B {}\n' >"$TMP/Reversi4ColorWpf/Model/B.cs"
expect_refused 'FAIL: project files missing from csproj: Model\B.cs'
rm "$TMP/Reversi4ColorWpf/Model/B.cs"
printf '<root />\n' >"$TMP/Reversi4ColorWpf/Model/B.resx"
expect_refused 'FAIL: project files missing from csproj: Model\B.resx'
rm "$TMP/Reversi4ColorWpf/Model/B.resx"
sed -i 's#<EmbeddedResource Include="Main.resx" />#<Compile Include="Main.resx" />#' "$TMP/Reversi4ColorWpf/Reversi4ColorWpf.csproj"
expect_refused 'FAIL: project files missing from csproj: Main.resx'
cp "$TMP/baseline.csproj" "$TMP/Reversi4ColorWpf/Reversi4ColorWpf.csproj"
sed -i 's#</ItemGroup>#<Compile Include="Ghost.cs" /></ItemGroup>#' "$TMP/Reversi4ColorWpf/Reversi4ColorWpf.csproj"
expect_refused 'FAIL: csproj entries without project files: Ghost.cs'
echo 'project files: ok'
