# Build the Windows installer with Inno Setup 6.
param(
  [Parameter(Mandatory)][string]$Version,
  [string]$OutDir = 'artifacts/installer'
)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'build-installer: Version must be X.Y.Z.' }
$root = Split-Path $PSScriptRoot -Parent
$compiler = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw "build-installer: Inno Setup 6 was not found: $compiler" }
$app = Join-Path $root 'artifacts/app/Reversi4ColorWpf.exe'
if (-not (Test-Path -LiteralPath $app)) { throw "build-installer: app executable was not found: $app" }
$out = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
New-Item -ItemType Directory -Force $out | Out-Null
$iss = Join-Path $root 'installer/Reversi4ColorWpf.iss'
& $compiler '/Qp' "/DAppVersion=$Version" "/O$out" $iss
if ($LASTEXITCODE -ne 0) { throw "build-installer: ISCC failed (exit $LASTEXITCODE)" }
$setup = Join-Path $out "Reversi4ColorWpf-Setup-$Version.exe"
if (-not (Test-Path -LiteralPath $setup)) { throw "build-installer: installer was not produced: $setup" }
$file = Get-Item -LiteralPath $setup
Write-Host "$($file.Name) $($file.Length)"
exit 0
