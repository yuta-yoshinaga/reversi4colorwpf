#!/usr/bin/env bash
# Only Windows can build and try the installer (scripts/test-installer.ps1). This checks what must not change by accident.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
python3 -I - "$ROOT" <<'P'
import pathlib, re, sys
root = pathlib.Path(sys.argv[1])
raw = (root / 'installer/Reversi4ColorWpf.iss').read_bytes()
assert raw.isascii(), 'the installer script must be ASCII'
assert '; Only tests use "no": on a CI machine, closing another program can freeze the machine.' in raw.decode(), 'test-only CloseApps comment is present'
assert re.search(r'^#ifndef CloseApps\n  #define CloseApps "yes"\n#endif$', raw.decode().replace('\r\n', '\n'), re.M), 'CloseApps defaults to yes'
assert 'CloseApplications={#CloseApps}' in raw.decode(), 'the installer uses the CloseApps setting'
test_installer = (root / 'scripts/test-installer.ps1').read_text()
assert "'/NOCLOSEAPPLICATIONS'" in test_installer, 'the installer test disables closing applications'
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
assert len(files) == 2 and all('ignoreversion' in line for line in files), files
assert files[0] == 'Source: "{#AppDir}\\Reversi4ColorWpf.exe"; DestDir: "{app}"; Flags: ignoreversion'
run = [line for line in iss.splitlines() if line.startswith('Filename: "{app}\\Reversi4ColorWpf.exe";')]
assert run == [
    'Filename: "{app}\\Reversi4ColorWpf.exe"; Description: "{cm:LaunchProgram,Reversi4ColorWpf}"; Flags: nowait postinstall skipifsilent; Check: not IsUpdate',
    'Filename: "{app}\\Reversi4ColorWpf.exe"; Flags: nowait; Check: IsUpdate',
], run
assert "ExpandConstant('{param:UPDATE|0}') = '1'" in iss
assert 'function PrepareToInstall(var NeedsRestart: Boolean): String;' in iss
updater = (root / 'Reversi4ColorWpf/Model/ReversiUpdater.cs').read_text()
for literal in ('Reversi4ColorWpf-Setup-', '/UPDATE=1', 'https://api.github.com/repos/yuta-yoshinaga/reversi4colorwpf/releases/latest'):
    assert literal in updater, literal
host = (root / 'Reversi4ColorWpf/UpdateHost.cs').read_text()
assert '{F6CB04A9-C8FC-4D18-A350-EAE64E2397D7}_is1' in host
release_workflow = (root / '.github/workflows/release-tag.yml').read_text()
assert "tag_prefix: ''" in release_workflow
# The exe holds .NET itself, so nothing has to be installed before. It is an x64 program.
assert 'IsDotNetInstalled' not in iss
assert setting('ArchitecturesAllowed') == 'x64compatible'
assert setting('MinVersion') == '10.0.14393'
# This would move the entry in the list of apps and the folder away from those of 1.x.
assert 'ArchitecturesInstallIn64BitMode' not in iss
# 1.x had this file. It must go away with an update.
assert re.search(r'^\[InstallDelete\]\nType: files; Name: "\{app\}\\Reversi4ColorWpf\.exe\.config"$', iss, re.M)

steps = ['setup-dotnet@', 'build-app.ps1', 'smoke-app.ps1', 'build-installer.ps1', 'test-installer.ps1', 'upload-artifact@']
for name, needed in {'ci.yml': steps,
                     'release-tag.yml': ['github-tag-action@', *steps, 'download-artifact@', 'package-app.sh', 'release-action@']}.items():
    text = (root / '.github/workflows' / name).read_text()
    order = [text.index(step) for step in needed]
    assert order == sorted(order), (name, needed, order)
    # Expressions in a script could run a crafted version as code.
    for line in text.splitlines():
        assert not (re.search(r'\.(ps1|sh)\b', line) and '${{' in line), (name, line)
for workflow_name in ('ci.yml', 'release-tag.yml'):
    workflow_text = (root / '.github/workflows' / workflow_name).read_text()
    assert './scripts/build-app.ps1 -Version 99.0.0 -OutDir artifacts/next/app' in workflow_text, workflow_name
    assert './scripts/build-installer.ps1 -Version 99.0.0 -AppDir artifacts/next/app -OutDir artifacts/next/installer -CloseApps no' in workflow_text, workflow_name
    installer_builds = [line.strip() for line in workflow_text.splitlines() if 'build-installer.ps1' in line and '-CloseApps no' in line]
    assert installer_builds == ['./scripts/build-installer.ps1 -Version 99.0.0 -AppDir artifacts/next/app -OutDir artifacts/next/installer -CloseApps no'], (workflow_name, installer_builds)
    assert '-NextInstaller artifacts/next/installer/Reversi4ColorWpf-Setup-99.0.0.exe' in workflow_text, workflow_name
ci = (root / '.github/workflows/ci.yml').read_text()
assert ci.index('smoke-app.ps1') < ci.index('tools/WindowTest') < ci.index('build-installer.ps1')
assert '    name: Windows App\n' in ci, 'the branch protection requires a check of this name'
release = (root / '.github/workflows/release-tag.yml').read_text()
for part in ('dry_run: true', 'artifactErrorsFailBuild: true', 'immutableCreate: true', 'commit: ${{ github.sha }}'):
    assert part in release, part
assert release.count('contents: write') == 1
assert release.count("if: needs.version.outputs.new_tag != ''") == 2, 'the build and the release run only for a new version'
print('windows installer: ok')
P
