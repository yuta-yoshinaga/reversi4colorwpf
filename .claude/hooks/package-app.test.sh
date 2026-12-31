#!/usr/bin/env bash
# scripts/package-app.sh <app-dir> <version> <out-dir> makes the zip to attach to a release.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd); TMP=$(mktemp -d); trap 'rm -rf "$TMP"' EXIT
fail(){ echo "FAIL $*"; exit 1; }
app(){ rm -rf "$TMP/app"; mkdir "$TMP/app"; printf 'MZexe' >"$TMP/app/Reversi4ColorWpf.exe"; printf '<c/>' >"$TMP/app/Reversi4ColorWpf.exe.config"; }
package(){ rm -rf "$TMP/out"; bash "$ROOT/scripts/package-app.sh" "$TMP/app" "$1" "$TMP/out" >"$TMP/log" 2>&1; }
refused(){ if package "$2"; then fail "accepted $1"; fi; [[ -s $TMP/log ]] || fail "no message for $1"; [[ -z $(ls -A "$TMP/out" 2>/dev/null) ]] || fail "left output for $1"; }

app; package 1.2.3 || { cat "$TMP/log"; fail 'refused a good app'; }
zip=Reversi4ColorWpf-1.2.3.zip
[[ $(ls "$TMP/out" | sort | tr '\n' ' ') == "$zip $zip.sha256 " ]] || fail "files: $(ls "$TMP/out")"
(cd "$TMP/out" && sha256sum -c --quiet "$zip.sha256") || fail 'checksum'
python3 -I - "$TMP/out/$zip" "$ROOT/LICENSE" <<'P' || fail 'zip content'
import sys, zipfile
z = zipfile.ZipFile(sys.argv[1])
d = 'Reversi4ColorWpf-1.2.3/'
assert sorted(z.namelist()) == [d + 'LICENSE', d + 'Reversi4ColorWpf.exe', d + 'Reversi4ColorWpf.exe.config'], z.namelist()
assert z.read(d + 'Reversi4ColorWpf.exe') == b'MZexe'
assert z.read(d + 'LICENSE') == open(sys.argv[2], 'rb').read()
P

app; rm "$TMP/app/Reversi4ColorWpf.exe"; refused 'a missing exe' 1.2.3
app; rm "$TMP/app/Reversi4ColorWpf.exe.config"; refused 'a missing config' 1.2.3
app; : >"$TMP/app/Reversi4ColorWpf.exe"; refused 'an empty exe' 1.2.3
app; printf 'text' >"$TMP/app/Reversi4ColorWpf.exe"; refused 'an exe without the MZ mark' 1.2.3
app; : >"$TMP/app/System.Resources.Extensions.dll"; refused 'an extra DLL' 1.2.3
app; : >"$TMP/app/Reversi4ColorWpf.pdb"; refused 'debug symbols' 1.2.3
app; refused 'an empty version' ''
app; refused 'a path as the version' ../1.2.3
app; refused 'a version with a prefix' v1.2.3
echo 'ok package-app'
