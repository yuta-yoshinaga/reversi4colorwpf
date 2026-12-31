; Built by scripts/build-installer.ps1 with Inno Setup 6. Keep this file in ASCII.
#ifndef AppVersion
  #error AppVersion must be supplied with /DAppVersion
#endif

[Setup]
; Never change this ID: updates find the existing installation by it.
AppId={{F6CB04A9-C8FC-4D18-A350-EAE64E2397D7}
AppName=Reversi4ColorWpf
AppVersion={#AppVersion}
AppVerName=Reversi4ColorWpf {#AppVersion}
UninstallDisplayName=Reversi4ColorWpf
AppPublisher=Y.Y Magic
AppPublisherURL=https://github.com/yuta-yoshinaga/reversi4colorwpf
AppSupportURL=https://github.com/yuta-yoshinaga/reversi4colorwpf
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\Reversi4ColorWpf
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
SetupIconFile=..\Reversi4ColorWpf\favicon.ico
UninstallDisplayIcon={app}\Reversi4ColorWpf.exe
OutputDir=..\artifacts\installer
OutputBaseFilename=Reversi4ColorWpf-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"

[Files]
Source: "..\artifacts\app\Reversi4ColorWpf.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\artifacts\app\Reversi4ColorWpf.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Reversi4ColorWpf"; Filename: "{app}\Reversi4ColorWpf.exe"
Name: "{autodesktop}\Reversi4ColorWpf"; Filename: "{app}\Reversi4ColorWpf.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Reversi4ColorWpf.exe"; Description: "{cm:LaunchProgram,Reversi4ColorWpf}"; Flags: nowait postinstall skipifsilent

[Code]
// The app needs .NET Framework 4.6.1, which older versions of Windows 10 do not have.
function InitializeSetup(): Boolean;
begin
  Result := IsDotNetInstalled(net461, 0);
  if not Result then
    SuppressibleMsgBox(FmtMessage(SetupMessage(msgWinVersionTooLowError), ['.NET Framework', '4.6.1']), mbCriticalError, MB_OK, IDOK);
end;

// Windows may release the lock of the executable shortly after the app exits, so wait about 3 seconds.
function IsAppLocked(AppPath: string): Boolean;
var
  LockFile: TFileStream;
  Retry: Integer;
begin
  Result := True;
  for Retry := 0 to 12 do
  begin
    if Retry > 0 then
      Sleep(250);
    try
      LockFile := TFileStream.Create(AppPath, fmOpenReadWrite or fmShareExclusive);
      LockFile.Free;
      Result := False;
      Exit;
    except
      // Still locked.
    end;
  end;
end;

// Windows cannot delete a running program, so do not start to uninstall while the app is open.
function InitializeUninstall(): Boolean;
var
  AppPath: string;
begin
  Result := True;
  AppPath := ExpandConstant('{app}\Reversi4ColorWpf.exe');
  if not FileExists(AppPath) then
    Exit;
  while IsAppLocked(AppPath) do
    if SuppressibleMsgBox(FmtMessage(SetupMessage(msgUninstallAppRunningError), ['Reversi4ColorWpf']), mbError, MB_OKCANCEL, IDCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
end;
