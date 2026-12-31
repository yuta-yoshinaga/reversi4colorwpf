# Install, update, start, and uninstall the app. Run it only in CI: it changes Windows for the current user.
param(
  [Parameter(Mandatory)][string]$OldInstaller,
  [Parameter(Mandatory)][string]$OldVersion,
  [Parameter(Mandatory)][string]$Installer,
  [Parameter(Mandatory)][string]$Version,
  [Parameter(Mandatory)][string]$LogDir
)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'test-installer: run this only in CI' }
$root = Split-Path $PSScriptRoot -Parent
$name = 'Reversi4ColorWpf'
$app = Join-Path $env:LOCALAPPDATA "Programs\$name"
$exe = Join-Path $app "$name.exe"
$settings = Join-Path $env:ProgramData 'Y.Y Magic\Reversi4colorWpf\AppSetting.xml'
$shortcuts = @('Programs', 'Desktop' | ForEach-Object { Join-Path ([Environment]::GetFolderPath($_)) "$name.lnk" })
$sources = @{
  "$name.exe" = Join-Path $root "artifacts/app/$name.exe"
  "$name.exe.config" = Join-Path $root "artifacts/app/$name.exe.config"
  'LICENSE' = Join-Path $root 'LICENSE'
}
# The uninstaller runs from another folder, so the path of its log must be absolute.
$LogDir = (New-Item -ItemType Directory -Force $LogDir).FullName

function Assert($Condition, [string]$Message) {
  if (-not $Condition) { throw "test-installer: FAILED: $Message" }
  Write-Host "ok: $Message"
}
function Get-Entries {
  $keys = 'HKCU:\Software', 'HKLM:\Software', 'HKLM:\Software\WOW6432Node' |
    ForEach-Object { "$_\Microsoft\Windows\CurrentVersion\Uninstall\*" }
  @(Get-ItemProperty $keys -ErrorAction SilentlyContinue |
    Where-Object { $_.PSObject.Properties['DisplayName'] -and $_.DisplayName -like "$name*" })
}
# PowerShell does not wait for a GUI program by itself.
function Invoke-Setup([string]$File, [string]$Log, [switch]$MustFail) {
  $arguments = '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$LogDir\$Log`""
  $process = Start-Process $File -PassThru -ArgumentList $arguments
  if (-not $process.WaitForExit(120000)) { $process.Kill(); throw "test-installer: FAILED: $Log did not end in 2 minutes" }
  Assert (($process.ExitCode -ne 0) -eq [bool]$MustFail) "$Log has exit code $($process.ExitCode)"
}
function Assert-Installed([string]$Expected) {
  $files = @(Get-ChildItem $app -Recurse -File -Force | Where-Object Name -NotLike 'unins*')
  Assert ($files.Count -eq $sources.Count) "only the files of the app are installed ($($files.Name -join ', '))"
  foreach ($file in $sources.Keys) {
    Assert ((Get-FileHash (Join-Path $app $file)).Hash -eq (Get-FileHash $sources[$file]).Hash) "$file equals its source"
  }
  $entries = @(Get-Entries)
  Assert ($entries.Count -eq 1) "the list of apps has one entry ($($entries.Count))"
  Assert ($entries[0].DisplayName -eq $name -and $entries[0].DisplayVersion -eq $Expected) "the entry is $name $Expected"
  Assert ($entries[0].PSPath -like '*HKEY_CURRENT_USER*') 'the entry belongs to the user, so no administrator is needed'
  foreach ($shortcut in $shortcuts) {
    Assert (Test-Path $shortcut) "$shortcut exists"
    Assert ((New-Object -ComObject WScript.Shell).CreateShortcut($shortcut).TargetPath -eq $exe) "$shortcut starts the app"
  }
}

Assert (-not (Test-Path $app) -and -not (Get-Entries)) 'nothing is installed yet'
foreach ($pair in @(@($OldInstaller, $OldVersion), @($Installer, $Version))) {
  $found = (Get-Item $pair[0]).VersionInfo.FileVersion.Trim()
  Assert ($found -in $pair[1], "$($pair[1]).0") "the installer has version $($pair[1]) ($found)"
}
$found = (Get-Item $sources["$name.exe"]).VersionInfo.FileVersion
Assert ($found -in $Version, "$Version.0") "the app has version $Version ($found)"

Invoke-Setup $OldInstaller 'install.log'
Assert-Installed $OldVersion
# The update must replace the old files, and must not add a second entry.
Set-Content $exe 'old'
Set-Content "$exe.config" 'old'
Invoke-Setup $Installer 'update.log'
Assert-Installed $Version

& (Join-Path $PSScriptRoot 'smoke-app.ps1') $exe
Assert (Test-Path $settings) 'the app saved its settings'

$game = Start-Process $exe -PassThru
foreach ($i in 1..60) {
  $game.Refresh()
  if ($game.HasExited -or $game.MainWindowHandle -ne 0) { break }
  Start-Sleep -Milliseconds 500
}
Assert (-not $game.HasExited -and $game.MainWindowHandle -ne 0) 'the app is open'
Invoke-Setup "$app\unins000.exe" 'uninstall-while-open.log' -MustFail
Start-Sleep -Seconds 2
Assert-Installed $Version
$game.Refresh()
Assert (-not $game.HasExited) 'the open game goes on'
[void]$game.CloseMainWindow()
Assert ($game.WaitForExit(15000)) 'the app ends when its window closes'

# Windows can keep the exe locked for a moment after the app has ended. The uninstaller must wait for that.
$lock = [IO.File]::Open($exe, 'Open', 'Read', 'Read')
$release = Start-ThreadJob { Start-Sleep -Milliseconds 1500; ($using:lock).Dispose() }
Invoke-Setup "$app\unins000.exe" 'uninstall.log'
$release | Receive-Job -Wait -AutoRemoveJob
# The uninstaller goes on in a copy of itself for a moment.
foreach ($i in 1..60) {
  $left = @(@($app) + $shortcuts | Where-Object { Test-Path $_ }) + @(Get-Entries | ForEach-Object PSPath)
  if (-not $left) { break }
  Start-Sleep -Milliseconds 500
}
Assert (-not $left) "the uninstaller removes everything ($left)"
Assert (Test-Path $settings) 'the settings stay'
Write-Host 'test-installer: ok'
exit 0
