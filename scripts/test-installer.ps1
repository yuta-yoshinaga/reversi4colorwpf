# Install, update, start, and uninstall the app. Run it only in CI: it changes Windows for the current user.
param(
  [Parameter(Mandatory)][string]$OldInstaller,
  [Parameter(Mandatory)][string]$OldVersion,
  [Parameter(Mandatory)][string]$Installer,
  [Parameter(Mandatory)][string]$Version,
  [Parameter(Mandatory)][string]$LogDir,
  [Parameter(Mandatory)][string]$NextInstaller,
  [Parameter(Mandatory)][string]$NextVersion,
  [Parameter(Mandatory)][string]$NextApp
)
# Nothing listens on this port, so no app started here may ask GitHub for a newer release.
$env:HTTPS_PROXY = 'http://127.0.0.1:9'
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
# A program of the CI machine sometimes holds the new exe. The installer would close it, and then the whole machine stops responding.
# So the installer must not close any program here.
# PowerShell does not wait for a GUI program by itself.
function Invoke-Setup([string]$File, [string]$Log, [switch]$MustFail, [switch]$Update) {
  $arguments = '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/NOCLOSEAPPLICATIONS', "/LOG=`"$LogDir\$Log`""
  if ($Update) { $arguments += '/UPDATE=1' }
  $process = Start-Process $File -PassThru -ArgumentList $arguments
  if (-not $process.WaitForExit(120000)) { $process.Kill(); throw "test-installer: FAILED: $Log did not end in 2 minutes" }
  Assert (($process.ExitCode -ne 0) -eq [bool]$MustFail) "$Log has exit code $($process.ExitCode)"
}
function Assert-Installed([string]$Expected, [string]$ExpectedExe = $sources["$name.exe"]) {
  $files = @(Get-ChildItem $app -Recurse -File -Force | Where-Object Name -NotLike 'unins*')
  Assert ($files.Count -eq $sources.Count) "only the files of the app are installed ($($files.Name -join ', '))"
  foreach ($file in $sources.Keys) {
    $source = if ($file -eq "$name.exe") { $ExpectedExe } else { $sources[$file] }
    Assert ((Get-FileHash (Join-Path $app $file)).Hash -eq (Get-FileHash $source).Hash) "$file equals its source"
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
# 1.x had it; Assert-Installed proves the update removes it.
Set-Content "$exe.config" 'old'
Invoke-Setup $Installer 'update.log'
Assert-Installed $Version

& (Join-Path $PSScriptRoot 'smoke-app.ps1') $exe
Assert (Test-Path $settings) 'the app saved its settings'
$nextInstallerPath = (Resolve-Path $NextInstaller).Path
$nextAppPath = (Resolve-Path $NextApp).Path
$exePath = (Resolve-Path $exe).Path
$nextVersionFound = (Get-Item $nextAppPath).VersionInfo.FileVersion.Trim()
Assert ($nextVersionFound -in $NextVersion, "$NextVersion.0") "the next app has version $NextVersion ($nextVersionFound)"
# The build needs the network; the test gives its own proxy to the app.
$closedProxy = $env:HTTPS_PROXY
Remove-Item Env:HTTPS_PROXY
dotnet run --project (Join-Path $root 'tools/WindowTest') -c Release -- update $exePath $nextInstallerPath $NextVersion
Assert ($LASTEXITCODE -eq 0) 'the installed app updates itself'
$env:HTTPS_PROXY = $closedProxy
Assert-Installed $NextVersion $nextAppPath

# An app that does not end: the update must give up before it deletes anything.
$locked = [IO.File]::Open($exe, 'Open', 'Read', 'Read')
Set-Content "$exe.config" 'planted'
try {
  Invoke-Setup $Installer 'update-locked.log' -Update -MustFail
  Assert ((Get-FileHash $exe).Hash -eq (Get-FileHash $nextAppPath).Hash) 'the locked app stays as it was'
  Assert (Test-Path "$exe.config") 'the update that gave up deleted nothing'
} finally { $locked.Dispose() }
Remove-Item "$exe.config" -Force

# An app that ends late: the update waits for it, and then opens the app.
$locked = [IO.File]::Open($exe, 'Open', 'Read', 'Read')
$release = Start-ThreadJob { Start-Sleep -Seconds 5; ($using:locked).Dispose() }
Invoke-Setup $Installer 'update-late.log' -Update
$release | Receive-Job -Wait -AutoRemoveJob
Assert-Installed $Version
$restarted = $null
foreach ($i in 1..60) {
  $restarted = Get-Process -Name $name -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
  if ($restarted) { break }
  Start-Sleep -Milliseconds 500
}
Assert ($null -ne $restarted) 'the app opens by itself after the update'
[void]$restarted.CloseMainWindow()
Assert ($restarted.WaitForExit(15000)) 'the opened app closes'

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
