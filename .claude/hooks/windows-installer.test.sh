#!/usr/bin/env bash
# Only Windows can build and try the installer (scripts/test-installer.ps1). This checks what must not change by accident.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
python3 -I - "$ROOT" <<'P'
import pathlib, re, sys
root = pathlib.Path(sys.argv[1])
raw = (root / 'installer/Reversi4ColorWpf.iss').read_bytes()
assert raw.isascii(), 'the installer script must be ASCII'
iss = raw.decode().replace('\r\n', '\n')
def setting(name):
    found = re.findall(rf'^{name}=(.*)$', iss, re.M)
    assert len(found) == 1, (name, found)
    return found[0]
# A changed ID would leave the installed app behind on every update.
assert setting('AppId') == '{{F6CB04A9-C8FC-4D18-A350-EAE64E2397D7}'
# Other Reversi apps of the same publisher use other names.
for name, value in {'AppName': 'Reversi4ColorWpf', 'UninstallDisplayName': 'Reversi4ColorWpf',
                    'DefaultDirName': r'{autopf}\Reversi4ColorWpf', 'PrivilegesRequired': 'lowest',
                    'AppVersion': '{#AppVersion}', 'VersionInfoVersion': '{#AppVersion}',
                    'OutputBaseFilename': 'Reversi4ColorWpf-Setup-{#AppVersion}'}.items():
    assert setting(name) == value, (name, setting(name))
files = [line for line in iss.splitlines() if line.startswith('Source:')]
assert len(files) == 3 and all('ignoreversion' in line for line in files), files
# The needed .NET version is the one the app targets.
target = re.search(r'<TargetFrameworkVersion>v([0-9.]+)<', (root / 'Reversi4ColorWpf/Reversi4ColorWpf.csproj').read_text()).group(1)
assert f"IsDotNetInstalled(net{target.replace('.', '')}, 0)" in iss and f"'{target}'" in iss, target

steps = ['build-app.ps1', 'smoke-app.ps1', 'build-installer.ps1', 'test-installer.ps1', 'upload-artifact@']
for name, needed in {'ci.yml': steps,
                     'release-tag.yml': ['github-tag-action@', *steps, 'download-artifact@', 'package-app.sh', 'release-action@']}.items():
    text = (root / '.github/workflows' / name).read_text()
    order = [text.index(step) for step in needed]
    assert order == sorted(order), (name, needed, order)
    # Expressions in a script could run a crafted version as code.
    for line in text.splitlines():
        assert not (re.search(r'\.(ps1|sh)\b', line) and '${{' in line), (name, line)
ci = (root / '.github/workflows/ci.yml').read_text()
assert '    name: Windows App\n' in ci, 'the branch protection requires a check of this name'
release = (root / '.github/workflows/release-tag.yml').read_text()
for part in ('dry_run: true', 'artifactErrorsFailBuild: true', 'immutableCreate: true', 'commit: ${{ github.sha }}'):
    assert part in release, part
assert release.count('contents: write') == 1
assert release.count("if: needs.version.outputs.new_tag != ''") == 2, 'the build and the release run only for a new version'
print('windows installer: ok')
P
