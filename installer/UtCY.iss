; UtCY installers. Built by tools/build-installer.ps1, which prepares the "stage" folder:
;   app      the files of UtCY, in both installers
;   runtime  .NET, only in the full installer
;   bin      cores and rule files, only in the full installer
; With /DUpdateOnly it makes the small installer for a folder that has the last two already.
#ifndef AppVersion
  #error Pass /DAppVersion=x.y.z
#endif
#ifndef Stage
  #error Pass /DStage=<folder with the files to install>
#endif
#ifndef RuntimeId
  #error Pass /DRuntimeId=<text of runtime\runtime.id>
#endif

[Setup]
AppId={{7B0C5B0E-6B0B-4E55-9C0D-5C6A1F0A7C21}
AppName=UtCY
AppVersion={#AppVersion}
AppVerName=UtCY {#AppVersion}
AppPublisher=Utady
AppPublisherURL=https://github.com/Utady/UtCY
AppSupportURL=https://github.com/Utady/UtCY/issues
AppUpdatesURL=https://github.com/Utady/UtCY/releases
VersionInfoVersion={#AppVersion}
VersionInfoDescription=UtCY Setup
; The app keeps its settings next to its exe, so it lives in a folder the user can write to.
DefaultDirName={localappdata}\Programs\UtCY
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
#ifdef UpdateOnly
DisableDirPage=yes
OutputBaseFilename=UtCY-Update-x64
#else
DisableDirPage=auto
LicenseFile=..\LICENSE
OutputBaseFilename=UtCY-Setup-x64
#endif
DisableWelcomePage=no
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.17763
SetupIconFile=..\v2rayN\v2rayN\Resources\UtCY.ico
UninstallDisplayIcon={app}\UtCY.exe
UninstallDisplayName=UtCY
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
LZMANumBlockThreads=4
LZMAUseSeparateProcess=yes
; The close request of Windows only hides UtCY in the tray, so the script below waits for a real exit.
; Half of an update would mix files of two versions.
AllowCancelDuringInstall=no
CloseApplications=no
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#Stage}\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
#ifndef UpdateOnly
Source: "{#Stage}\runtime\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Cores and rule files are updated from inside the app, so an upgrade leaves the existing ones alone.
Source: "{#Stage}\bin\*"; DestDir: "{app}\bin"; Excludes: "\mihomo\*"; Flags: onlyifdoesntexist recursesubdirs createallsubdirs
; The update of mihomo inside the app brings an exe with another name.
Source: "{#Stage}\bin\mihomo\*"; DestDir: "{app}\bin\mihomo"; Flags: onlyifdoesntexist; Check: not HasNewerMihomo
#endif

[Icons]
Name: "{autoprograms}\UtCY"; Filename: "{app}\UtCY.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\UtCY"; Filename: "{app}\UtCY.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\UtCY.exe"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,UtCY}"; Flags: nowait postinstall skipifsilent
; An update started from inside the app runs silently and opens the app again.
Filename: "{app}\UtCY.exe"; WorkingDir: "{app}"; Flags: nowait; Check: IsSelfUpdate

[Code]
function IsSelfUpdate: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;

function HasNewerMihomo: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\bin\mihomo\mihomo-windows-amd64-v1.exe'));
end;

// Says what happens to the version that is there
procedure InitializeWizard;
var
  Old, Text: String;
begin
  if not RegQueryStringValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\'
    + ExpandConstant('{#SetupSetting("AppId")}') + '_is1', 'DisplayVersion', Old) then
    exit;
  if Old = '{#AppVersion}' then
    Text := 'UtCY {#AppVersion} is installed already. Setup will install it again.'
  else
    Text := 'UtCY ' + Old + ' was found on this computer. Setup will replace it with version {#AppVersion}.';
  WizardForm.WelcomeLabel2.Caption := Text + #13#10 + #13#10
    + 'Your servers, subscriptions and settings stay as they are. Files that only the old version needed are deleted.' + #13#10 + #13#10
    + 'Click Next to continue, or Cancel to exit Setup.';
end;

// A running exe cannot be opened for writing.
function IsLocked(const FileName: String): Boolean;
var
  Stream: TFileStream;
begin
  Result := False;
  if not FileExists(FileName) then
    exit;
  try
    Stream := TFileStream.Create(FileName, fmOpenReadWrite or fmShareExclusive);
    Stream.Free;
  except
    Result := True;
  end;
end;

function IsRunning: Boolean;
begin
  Result := IsLocked(ExpandConstant('{app}\UtCY.exe'))
    or IsLocked(ExpandConstant('{app}\bin\xray\xray.exe'))
    or IsLocked(ExpandConstant('{app}\bin\sing_box\sing-box.exe'))
    or IsLocked(ExpandConstant('{app}\bin\mihomo\mihomo.exe'))
    or IsLocked(ExpandConstant('{app}\bin\mihomo\mihomo-windows-amd64-v1.exe'));
end;

function WaitForExit(Seconds: Integer): Boolean;
var
  I: Integer;
begin
  for I := 1 to Seconds * 4 do
  begin
    if not IsRunning then
      break;
    Sleep(250);
  end;
  Result := not IsRunning;
end;

const
  RunningText = 'UtCY is running. Right-click its icon next to the clock, choose Exit, and then click Retry.';

#ifdef UpdateOnly
// What the small installer leaves out must be there already, and be the .NET it was built for.
function IsComplete: Boolean;
var
  Id: AnsiString;
  Bin: String;
begin
  Bin := ExpandConstant('{app}\bin\');
  Result := FileExists(ExpandConstant('{app}\UtCY.exe'))
    and LoadStringFromFile(ExpandConstant('{app}\runtime.id'), Id) and (Trim(String(Id)) = '{#RuntimeId}')
    and FileExists(Bin + 'xray\xray.exe') and FileExists(Bin + 'sing_box\sing-box.exe')
    and (FileExists(Bin + 'mihomo\mihomo.exe') or HasNewerMihomo);
end;
#endif

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
#ifdef UpdateOnly
  if not IsComplete then
  begin
    Result := 'This small update does not fit the installed version. Please use UtCY-Setup-x64.exe, it keeps your servers and settings.';
    exit;
  end;
#endif
  if WizardSilent then
  begin
    if not WaitForExit(30) then
      Result := 'UtCY is still running.';
    exit;
  end;
  while not WaitForExit(1) do
    if MsgBox(RunningText, mbInformation, MB_RETRYCANCEL) <> IDRETRY then
    begin
      Result := 'UtCY is still running.';
      exit;
    end;
end;

var
  Installed: Boolean;
  OldFiles: TArrayOfString;

// files.txt lists the files of UtCY and .NET. Whatever the previous version had and this one has not is deleted,
// so the folder does not grow with every update. Cores, rule files and settings are never in the list.
procedure RemoveOldFiles;
var
  NewFiles: TArrayOfString;
  I, J: Integer;
  Name: String;
  Found: Boolean;
begin
  if not LoadStringsFromFile(ExpandConstant('{app}\files.txt'), NewFiles) or (GetArrayLength(NewFiles) = 0) then
    exit;
  for I := 0 to GetArrayLength(OldFiles) - 1 do
  begin
    Name := Lowercase(Trim(OldFiles[I]));
    if (Name = '') or (Pos('..', Name) > 0) or (Pos(':', Name) > 0) or (Pos('\', Name) = 1) or (Pos('/', Name) > 0)
      or (Pos('bin\', Name) = 1) or (Pos('gui', Name) = 1) then
      continue;
    Found := False;
    for J := 0 to GetArrayLength(NewFiles) - 1 do
      if Lowercase(Trim(NewFiles[J])) = Name then
      begin
        Found := True;
        break;
      end;
    if Found then
      continue;
    DeleteFile(ExpandConstant('{app}\') + Name);
    if Pos('\', Name) > 0 then
      RemoveDir(ExtractFileDir(ExpandConstant('{app}\') + Name));
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
    LoadStringsFromFile(ExpandConstant('{app}\files.txt'), OldFiles);
  if CurStep = ssPostInstall then
  begin
    Installed := True;
    RemoveOldFiles;
  end;
end;

// The app has closed itself for the update, so it is opened again when the update could not be installed.
procedure DeinitializeSetup;
var
  App: String;
  Code: Integer;
begin
  App := ExpandConstant('{param:DIR|}') + '\UtCY.exe';
  if IsSelfUpdate and not Installed and FileExists(App) and not IsLocked(App) then
    Exec(App, '', ExtractFileDir(App), SW_SHOWNORMAL, ewNoWait, Code);
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  while not WaitForExit(1) do
  begin
    if UninstallSilent then
      Result := WaitForExit(10)
    else
      Result := MsgBox(RunningText, mbInformation, MB_RETRYCANCEL) = IDRETRY;
    if not Result then
      exit;
  end;
end;

procedure RemoveAutoStart;
var
  Name: String;
  Code: Integer;
begin
  // Same name as AutoStartupHandler.GetAutoRunNameWindows: hash of the folder with its trailing backslash
  Name := 'UtCYAutoRun_' + GetMD5OfString(Utf8Encode(ExpandConstant('{app}\')));
  RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', Name);
  // UtCY creates a task instead when it runs as administrator. Deleting that one needs the same rights.
  if Exec(ExpandConstant('{sys}\schtasks.exe'), '/Query /TN "' + Name + '"', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0) then
    if Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /F /TN "' + Name + '"', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code <> 0) and not UninstallSilent then
      ShellExec('runas', ExpandConstant('{sys}\schtasks.exe'), '/Delete /F /TN "' + Name + '"', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

const
  // Same name as KillSwitchRules.Name
  KillSwitchRule = 'advfirewall firewall delete rule name="UtCY Kill Switch"';

function HasKillSwitch: Boolean;
var
  Code: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\netsh.exe'), 'advfirewall firewall show rule name="UtCY Kill Switch"', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

// UtCY removes the rules of the Kill Switch when it exits. After a crash they can still be there, and without UtCY
// the apps would stay without internet. This needs administrator rights, so Windows asks for them.
procedure RemoveKillSwitch;
var
  Code: Integer;
begin
  if not HasKillSwitch then
    exit;
  if not Exec(ExpandConstant('{sys}\netsh.exe'), KillSwitchRule, '', SW_HIDE, ewWaitUntilTerminated, Code) or (Code <> 0) then
    ShellExec('runas', ExpandConstant('{sys}\netsh.exe'), KillSwitchRule, '', SW_HIDE, ewWaitUntilTerminated, Code);
  if HasKillSwitch and not UninstallSilent then
    MsgBox('The Kill Switch still blocks some apps. To remove it, open Windows Defender Firewall with Advanced Security, choose Outbound Rules and delete the rules named "UtCY Kill Switch".', mbInformation, MB_OK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  App: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    RemoveAutoStart;
    RemoveKillSwitch;
  end;
  if CurUninstallStep <> usPostUninstall then
    exit;

  App := ExpandConstant('{app}\');
  DelTree(App + 'guiTemps', True, True, True);
  DelTree(App + 'guiLogs', True, True, True);
  DelTree(App + 'binConfigs', True, True, True);

  if DirExists(App + 'guiConfigs') and not UninstallSilent then
    if MsgBox('Also delete your servers, subscriptions, settings and backups?' + #13#10 + #13#10
      + 'Choose No to keep them for a later installation.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
    begin
      DelTree(App + 'guiConfigs', True, True, True);
      DelTree(App + 'guiBackups', True, True, True);
      DelTree(App + 'guiFonts', True, True, True);
      DelTree(App + 'bin', True, True, True);
    end;
  RemoveDir(App);
end;
