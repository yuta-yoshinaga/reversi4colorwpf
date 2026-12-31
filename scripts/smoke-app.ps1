# Start the app, wait for its main window, and close it. A crash shows another title or none.
param([Parameter(Mandatory)][string]$Exe, [string]$Title = 'Reversi', [int]$TimeoutSeconds = 30)
$ErrorActionPreference = 'Stop'
$pattern = "^$([regex]::Escape($Title))( - |$)"
$stdout = [System.IO.Path]::GetTempFileName()
$process = $null
$oldHttpsProxy = $env:HTTPS_PROXY
try {
  # Nothing listens there, so the app cannot ask GitHub, whose newer release would open a question.
  $env:HTTPS_PROXY = 'http://127.0.0.1:9'
  $process = Start-Process (Resolve-Path $Exe) -PassThru -RedirectStandardOutput $stdout
  $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
  do {
    Start-Sleep -Milliseconds 500
    $process.Refresh()
    if ($process.HasExited) { throw "smoke-app: the process ended at once (exit $($process.ExitCode))" }
  } until ($process.MainWindowTitle -match $pattern -or (Get-Date) -gt $deadline)
  # An error dialog may follow the first window.
  Start-Sleep -Seconds 3
  $process.Refresh()
  if ($process.HasExited) { throw "smoke-app: the process ended after its window opened (exit $($process.ExitCode))" }
  if ($process.MainWindowTitle -notmatch $pattern) { throw "smoke-app: the window title is '$($process.MainWindowTitle)', not '$Title'" }
  if (-not $process.Responding) { throw 'smoke-app: the window does not respond' }
  [void]$process.CloseMainWindow()
  if (-not $process.WaitForExit(10000)) { throw 'smoke-app: the window did not close' }
  Get-Content $stdout | ForEach-Object { "app: $_" }
  # A message from one of these means that the window or the files of the app failed.
  $lines = @(Get-Content $stdout)
  if (-not ($lines | Where-Object { $_ -like 'Window_SizeChanged()*' })) { throw 'smoke-app: no Window_SizeChanged() output was captured' }
  $startupErrors = @($lines | Where-Object { $_ -match '^(MainWindow\(|SaveXmlFile\(|SaveGame\()' })
  if ($startupErrors.Count -gt 0) { throw "smoke-app: startup exception: $($startupErrors -join [Environment]::NewLine)" }
  Write-Output "smoke-app: ok (window '$($process.MainWindowTitle)')"
} finally {
  if ($process -and -not $process.HasExited) { Stop-Process -Id $process.Id -Force }
  Remove-Item $stdout -Force -ErrorAction SilentlyContinue
  if ($null -eq $oldHttpsProxy) { Remove-Item Env:HTTPS_PROXY -ErrorAction SilentlyContinue } else { $env:HTTPS_PROXY = $oldHttpsProxy }
}
exit 0
