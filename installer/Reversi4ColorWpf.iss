; Built by scripts/build-installer.ps1 with Inno Setup 6. Keep this file in ASCII.
#ifndef AppDir
  #define AppDir "..\artifacts\app"
#endif
#ifndef AppVersion
  #error AppVersion must be supplied with /DAppVersion
#endif
; Only tests use "no": on a CI machine, closing another program can freeze the machine.
#ifndef CloseApps
  #define CloseApps "yes"
#endif

[Setup]
CloseApplications={#CloseApps}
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
; The app is self-contained and runs on supported 64-bit Windows 10 and later.
ArchitecturesAllowed=x64compatible
; Windows 10 version 1607 is the minimum supported release.
MinVersion=10.0.14393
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
Source: "{#AppDir}\Reversi4ColorWpf.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

; Remove the configuration file shipped by 1.x during upgrades.
[InstallDelete]
Type: files; Name: "{app}\Reversi4ColorWpf.exe.config"

[Icons]
Name: "{autoprograms}\Reversi4ColorWpf"; Filename: "{app}\Reversi4ColorWpf.exe"
Name: "{autodesktop}\Reversi4ColorWpf"; Filename: "{app}\Reversi4ColorWpf.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Reversi4ColorWpf.exe"; Description: "{cm:LaunchProgram,Reversi4ColorWpf}"; Flags: nowait postinstall skipifsilent; Check: not IsUpdate
Filename: "{app}\Reversi4ColorWpf.exe"; Flags: nowait; Check: IsUpdate

[Code]
// Released apps start the installer with /UPDATE=1 (Model/ReversiUpdater.cs), so this must keep working.
function IsUpdate(): Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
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

// This runs before [InstallDelete], so an update that cannot go on leaves the old version whole.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  AppPath: string;
  Retry: Integer;
begin
  Result := '';
  AppPath := ExpandConstant('{app}\Reversi4ColorWpf.exe');
  if IsUpdate() and FileExists(AppPath) then
  begin
    for Retry := 1 to 10 do
      if not IsAppLocked(AppPath) then
        Exit;
    Result := 'Reversi4ColorWpf is still running, so it was not updated. Close it and try again.';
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
