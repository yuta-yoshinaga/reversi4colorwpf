# Play in the real windows and take pictures of them.
# Run it with Windows PowerShell, which uses the same .NET Framework as the app and an STA thread.
# It deletes the files that the app keeps, so it needs -Force outside of CI.
param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$OutDir, [switch]$Force)
$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'try-windows: this deletes your settings; add -Force to run it' }
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Drawing
$app = [Reflection.Assembly]::LoadFrom((Resolve-Path $Exe).Path)
$application = [Windows.Application]::new()
$application.ShutdownMode = 'OnExplicitShutdown'
$type = $app.GetType('Reversi4colorWpf.MainWindow', $true)
$any = [Reflection.BindingFlags]'Instance,NonPublic,Public'
$data = Join-Path $env:ProgramData 'Y.Y Magic\Reversi4colorWpf'
if (Test-Path $data) { Get-ChildItem $data -Filter *.xml | Remove-Item }
New-Item $OutDir -ItemType Directory -Force | Out-Null
$OutDir = (Resolve-Path $OutDir).Path

function Get-Member1($Object, [string]$Name) { return , $Object.GetType().GetField($Name, $any).GetValue($Object) }
# Unary comma keeps an array argument whole.
function Invoke-Member1($Object, [string]$Name, [object[]]$Arguments = @()) { [void]$Object.GetType().GetMethod($Name, $any).Invoke($Object, $Arguments) }
function Invoke-Events { [Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([Action] {}, [Windows.Threading.DispatcherPriority]::Background) }
function Wait-Until([scriptblock]$Condition, [string]$What) {
  $deadline = (Get-Date).AddSeconds(30)
  while (-not (& $Condition)) {
    if ((Get-Date) -gt $deadline) { throw "try-windows: waited too long for $What" }
    Invoke-Events
    Start-Sleep -Milliseconds 20
  }
}
function Assert([bool]$Condition, [string]$What) { if (-not $Condition) { throw "try-windows: failed: $What" }; Write-Host "ok: $What" }
function Save-Picture($Window, [string]$Name) {
  # The window redraws the board a moment after its size changed.
  $until = (Get-Date).AddMilliseconds(500)
  while ((Get-Date) -lt $until) { Invoke-Events; Start-Sleep -Milliseconds 20 }
  $content = $Window.Content
  $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new([int]$content.ActualWidth, [int]$content.ActualHeight, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
  $visual = [Windows.Media.DrawingVisual]::new()
  $context = $visual.RenderOpen()
  $rect = [Windows.Rect]::new(0, 0, $content.ActualWidth, $content.ActualHeight)
  $context.DrawRectangle($Window.Background, $null, $rect)
  $context.DrawRectangle([Windows.Media.VisualBrush]::new($content), $null, $rect)
  $context.Close()
  $bitmap.Render($visual)
  $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
  $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
  $stream = [IO.File]::Create((Join-Path $OutDir "$Name.png"))
  $encoder.Save($stream)
  $stream.Dispose()
}
function Get-Moves($Window) { return (Get-Member1 $Window 'textBox_moves').Text }
function Test-Idle($Window) { $play = Get-Member1 $Window 'm_ReversiPlay'; return $play.mPlayLock -eq 0 -and $play.mResetPending -eq 0 }
function Get-Cell($Window, [int]$Y, [int]$X) { return Get-Member1 $Window ('canvas_x{0:00}_y{1:00}' -f $X, $Y) }
function Open-Game([string]$Moves) {
  $window = [Activator]::CreateInstance($type)
  $window.Show()
  Wait-Until { (Get-Member1 $window 'drawText')[2, 4] -ne $null -and (Get-Moves $window) -eq $Moves -and (Test-Idle $window) } "a window with the moves '$Moves'"
  return $window
}
function Invoke-Button($Window, [string]$Name) {
  (Get-Member1 $Window $Name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
}

# A cast would use the WPF converter, which does not know 'None'.
function Send-Key($Window, [string]$Key, [int]$Times = 1, [string]$Modifiers = 'None') {
  for ($i = 0; $i -lt $Times; $i++) { Invoke-Member1 $Window 'HandleKey' @([Enum]::Parse([Windows.Input.Key], $Key), [Enum]::Parse([Windows.Input.ModifierKeys], $Modifiers)) }
}

$window = Open-Game ''
Assert (-not (Get-Member1 $window 'btn_undo').IsEnabled) 'UNDO is disabled without a move'
Save-Picture $window 'start'
# The first arrow shows the cursor in the middle, at g7. Black can play at e3.
$source = [Windows.PresentationSource]::FromVisual($window)
$keyEvent = [Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice, $source, 0, [Windows.Input.Key]::Up)
$keyEvent.RoutedEvent = [Windows.Input.Keyboard]::PreviewKeyDownEvent
$window.RaiseEvent($keyEvent)
Assert ($keyEvent.Handled -and (Get-Member1 $window 'keyboardCursor').visible) 'an arrow key shows the cursor'
Send-Key $window 'Up' 4
Send-Key $window 'Left' 2
Save-Picture $window 'cursor'
Send-Key $window 'Enter'
Wait-Until { (Get-Moves $window).StartsWith('1e3 2') -and (Test-Idle $window) } 'the answers of the CPUs'
$moves = Get-Moves $window
Assert ($moves.Split(' ').Count -ge 4) "every CPU played: $moves"
Assert (Get-Member1 $window 'btn_undo').IsEnabled 'UNDO is enabled after a move'
Send-Key $window 'Escape'
Assert (-not (Get-Member1 $window 'keyboardCursor').visible) 'Escape hides the cursor'
Save-Picture $window 'played'
Assert ((Get-Cell $window 2 4).Children.Count -eq 1) 'a square keeps only its last picture'
$window.Width = 500; $window.Height = 520
Save-Picture $window 'small'
Assert ((Get-Member1 $window 'btn_undo').ActualHeight -ge 20) 'the buttons stay visible in a small window'

# Another color must not cost the game, and a new rule must start one. The first setting is what the window works with.
$setting = (Get-Member1 $window 'm_AppSettings').Clone()
$setting.mPlayerColor2 = [Drawing.Color]::Yellow
Invoke-Member1 $window 'ApplySettings' @($setting)
Wait-Until { Test-Idle $window } 'the new color'
Assert ((Get-Moves $window) -eq $moves) 'the game goes on after a change of a color'
Save-Picture $window 'yellow'
$window.Close()

$window = Open-Game $moves
Assert $true 'the game goes on after a restart'
Assert ((Get-Member1 $window 'm_AppSettings').mPlayerColor2.R -eq 255) 'the color was saved'
Send-Key $window 'Z' 1 'Control'
Wait-Until { (Get-Moves $window) -eq '' -and (Test-Idle $window) } 'the undo'
Assert (-not (Get-Member1 $window 'btn_undo').IsEnabled) 'UNDO is disabled again'
Assert (-not (Test-Path (Join-Path $data 'Save.xml'))) 'there is no save without a move'

# A win against the normal CPU counts, and a game with an undo (player 0) does not.
Invoke-Member1 $window 'GameResultMsg' @(1, 1, 1)
Invoke-Member1 $window 'GameResultMsg' @(2, 0, 1)
# Windows PowerShell reads this file as ANSI, so it holds only ASCII.
Assert ($window.Title -match '^Reversi - \S+ 1\S 0\S 0\S$') "the title shows the record: $($window.Title)"
$setting = (Get-Member1 $window 'm_AppSettings').Clone()
$setting.mMasuCntMenu = 1; $setting.mMasuCnt = 8; $setting.mMode = 1
Invoke-Member1 $window 'ApplySettings' @($setting)
Wait-Until { (Test-Idle $window) -and (Get-Moves $window) -eq '' } 'a game of four people on a small board'
Assert ($window.Title -eq 'Reversi') 'there is no record without a CPU'
Save-Picture $window 'eight'

# The strong CPU, player 4 and the dark theme.
$setting = (Get-Member1 $window 'm_AppSettings').Clone()
$setting.mMode = 0; $setting.mType = 2; $setting.mPlayer = 4; $setting.mTheme = 1; $setting.mMasuCntMenu = 3; $setting.mMasuCnt = 12
Invoke-Member1 $window 'ApplySettings' @($setting)
Wait-Until { (Get-Moves $window).Split(' ').Count -eq 3 -and (Test-Idle $window) } 'the opening of three CPUs'
$point = (Get-Member1 $window 'm_ReversiPlay').mReversi.getPoint(4, 0)
$watch = [Diagnostics.Stopwatch]::StartNew()
Invoke-Member1 $window 'PlaySquare' @($point.y, $point.x)
Wait-Until { (Get-Moves $window).Split(' ').Count -ge 7 -and (Test-Idle $window) } 'the answers of the strong CPUs'
Write-Host "three strong CPUs answered in $($watch.ElapsedMilliseconds) ms"
Save-Picture $window 'dark'

$settingType = $app.GetType('Reversi4colorWpf.SettingWindow', $true)
$settings = [Activator]::CreateInstance($settingType, @($setting.Clone()))
$settings.Show()
Save-Picture $settings 'setting'
$strong = Get-Member1 $settings 'radioButtonType3'
Assert ($strong.IsEnabled -and $strong.IsChecked) 'the strong CPU can be chosen'
(Get-Member1 $settings 'radioButtonType4').IsChecked = $true
(Get-Member1 $settings 'comboBoxTheme').SelectedIndex = 2
Invoke-Member1 $settings 'loadSettingForm'
Assert ($settings.mSetting.mType -eq 3 -and $settings.mSetting.mTheme -eq 2) 'the fairly strong CPU and the theme are read from the window'
$settings.Close()

# F2 starts a new game.
$old = Get-Moves $window
Send-Key $window 'F2'
Wait-Until { (Get-Moves $window) -ne $old -and (Get-Moves $window).Split(' ').Count -eq 3 -and (Test-Idle $window) } 'a new game with F2'
$window.Close()

# A broken save must not stop the app.
Get-ChildItem $data -Filter *.xml | Remove-Item
Set-Content (Join-Path $data 'Save.xml') 'broken'
$window = Open-Game ''
Assert $true 'a broken save starts a new game'
$window.Close()

Get-ChildItem $data -Filter *.xml | Remove-Item
Write-Host 'try-windows: ok'
exit 0
