; BackstageLoop installer (Inno Setup 6)
; Built by build.bat (or the GitHub Actions workflow) after "dotnet publish" has filled ..\publish

#define AppName "BackstageLoop"
#define AppFullName "Headset and soundbar switch"
#ifndef AppVersion
  ; Same source as the app: version.txt next to BackstageLoop.csproj.
  #define VersionFile FileOpen(ExtractFilePath(RemoveBackslash(SourcePath)) + "version.txt")
  #define AppVersion Trim(FileRead(VersionFile))
  #expr FileClose(VersionFile)
#endif
#define AppExe "BackstageLoop.exe"
#define AppPublisher "Redrix"
#define AppURL "https://github.com/RedrixTTV/BackstageLoop"
#define AppWebsite "https://redrixttv.github.io/BackstageLoop/"
; Never change this GUID: it is how a new installer recognises an existing install.
#define AppGuid "BC087465-B1C9-460B-A340-38D232984BB5"
; This app was called Creative Stage Arc up to 1.3.0. Setup removes that install (keeping its settings,
; which are moved into %LocalAppData%\BackstageLoop) so the two never run side by side.
#define OldName "Creative Stage Arc"
#define OldGuid "7527486C-2EAC-4450-B1D5-14F30DC5C72C"
#define OldExe "CreativeStageArc.exe"
; Same Run value the app's "Start with Windows" setting writes.
#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"
#define RunValue "BackstageLoop"
#define OldRunValue "CreativeStageArc"

[Setup]
AppId={{{#AppGuid}}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppWebsite}
AppSupportURL={#AppURL}
AppUpdatesURL={#AppURL}/releases/latest
; Installs for all users into Program Files (64-bit). The folder can be changed on the first install.
DefaultDirName={autopf}\{#AppName}
; Updates reuse the existing folder, shortcuts and options and skip those pages.
DisableDirPage=auto
DisableProgramGroupPage=auto
UsePreviousAppDir=yes
UsePreviousTasks=yes
VersionInfoVersion={#AppVersion}
VersionInfoProductVersion={#AppVersion}
VersionInfoCompany={#AppPublisher}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} ({#AppFullName}) Setup
DefaultGroupName={#AppName}
AllowNoIcons=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
; Setup closes the running app (and Creative Stage Arc) before replacing it, and reopens it after an update.
AppMutex=BackstageLoop.SingleInstance,CreativeStageArc.SingleInstance
CloseApplications=force
RestartApplications=yes
SetupIconFile=..\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
; Tells Explorer to refresh icons after install, so shortcuts pick up the app icon straight away.
ChangesAssociations=yes
; Settings are per user (%LocalAppData%) on purpose; the code below only tidies the installing user's old copies.
UsedUserAreasWarning=no
Compression=lzma2/max
SolidCompression=yes
#ifdef Sign
; Signing: build.bat passes /DSign and /Ssigncmd=... when sign.local.bat exists (see SIGNING.md).
; The installer and its uninstaller are both signed.
SignTool=signcmd
SignedUninstaller=yes
#endif
OutputDir=..\dist
OutputBaseFilename={#AppName}-{#AppVersion}-Setup

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon";   Description: "Create a &desktop shortcut";              GroupDescription: "Shortcuts:"
Name: "startmenuicon"; Description: "Create a &Start menu shortcut";           GroupDescription: "Shortcuts:"
Name: "startup";       Description: "Start {#AppName} when you &sign in (in the tray)"; GroupDescription: "Startup:"; Flags: unchecked

[InstallDelete]
; Files an older build may have left in this folder. Settings are kept (they live in the user's profile).
Type: filesandordirs; Name: "{app}\wwwroot"
Type: filesandordirs; Name: "{app}\Assets"
Type: filesandordirs; Name: "{app}\runtimes"
Type: files;          Name: "{app}\WebView2Loader.dll"
Type: files;          Name: "{app}\Microsoft.Web.WebView2.*.dll"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Licence and third-party notices.
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}";           Filename: "{app}\{#AppExe}"; IconFilename: "{app}\{#AppExe}"; IconIndex: 0; Tasks: startmenuicon
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"; Tasks: startmenuicon
Name: "{autodesktop}\{#AppName}";     Filename: "{app}\{#AppExe}"; IconFilename: "{app}\{#AppExe}"; IconIndex: 0; Tasks: desktopicon

[Registry]
; Same value the app's "Start with Windows" setting uses, so the two stay in step.
Root: HKCU; Subkey: "{#RunKey}"; ValueType: string; ValueName: "{#RunValue}"; \
  ValueData: """{app}\{#AppExe}"" --tray"; Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\{#AppExe}"; Description: "Launch {#AppName} now"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
const
  UninstallRoot = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\';

var
  // Whether the app (under either name) was set to start at sign-in before this setup ran. The Run value is
  // the one source of truth for it, whether an earlier installer or the app's own setting wrote it.
  StartedAtSignIn: Boolean;
  StartupTaskSynced: Boolean;

function InitializeSetup: Boolean;
var
  Installed: String;
begin
  Result := True;
  StartedAtSignIn := RegValueExists(HKCU, '{#RunKey}', '{#RunValue}') or
                     RegValueExists(HKCU, '{#RunKey}', '{#OldRunValue}');
  if RegQueryStringValue(HKLM, UninstallRoot + '{{#AppGuid}}_is1', 'DisplayVersion', Installed) or
     RegQueryStringValue(HKCU, UninstallRoot + '{{#AppGuid}}_is1', 'DisplayVersion', Installed) then
  begin
    if (Installed = '{#AppVersion}') and (not WizardSilent) then
      Result := MsgBox('{#AppName} {#AppVersion} is already installed. Reinstall it?', mbConfirmation, MB_YESNO) = IDYES;
  end;
end;

// The startup option shows what is actually set right now, whichever way it was set.
procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpSelectTasks) and (not StartupTaskSynced) then
  begin
    StartupTaskSynced := True;
    if StartedAtSignIn then WizardSelectTasks('startup') else WizardSelectTasks('!startup');
  end;
end;

// Silently run one old install's uninstaller, if that install is there. Creative Stage Arc's uninstaller keeps
// the settings when run silently.
procedure RemoveOld(Root: Integer; Guid: String);
var
  Uninstaller: String;
  ResultCode: Integer;
begin
  if RegQueryStringValue(Root, UninstallRoot + '{' + Guid + '}_is1', 'UninstallString', Uninstaller) then
  begin
    Uninstaller := RemoveQuotes(Uninstaller);
    if FileExists(Uninstaller) then
    begin
      Log('Removing {#OldName}: ' + Uninstaller);
      Exec(Uninstaller, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Result := '';
  // A running Creative Stage Arc would hold its files open; it is being replaced, so close it. If it had the
  // headset muted, BackstageLoop unmutes it on its first start (the setting carries over).
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#OldExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  RemoveOld(HKLM, '{#OldGuid}');
  RemoveOld(HKCU, '{#OldGuid}');
end;

// Settings move from %LocalAppData%\CreativeStageArc (Creative Stage Arc 1.2.0-1.3.0) or %AppData%\CreativeStageArc
// (1.0.x). The app also does this itself on its first start, for every Windows user; doing it here covers the
// user running setup straight away. What is already in the new folder always wins.
procedure MoveOldSettings;
var
  NewDir, NewFile, OldFile: String;
begin
  NewDir := ExpandConstant('{localappdata}\{#AppName}');
  NewFile := NewDir + '\settings.json';
  OldFile := ExpandConstant('{localappdata}\CreativeStageArc\settings.json');
  if not FileExists(OldFile) then OldFile := ExpandConstant('{userappdata}\CreativeStageArc\settings.json');
  if FileExists(OldFile) and not FileExists(NewFile) then
  begin
    ForceDirectories(NewDir);
    if FileCopy(OldFile, NewFile, True) then
    begin
      DeleteFile(OldFile);
      Log('Moved settings from ' + OldFile + ' to ' + NewFile);
    end;
  end;
end;

// Shortcuts and folders Creative Stage Arc left behind (its uninstaller removes its own, these cover older
// per-user installs).
procedure RemoveOldShortcuts;
begin
  DeleteFile(ExpandConstant('{userdesktop}\{#OldName}.lnk'));
  DeleteFile(ExpandConstant('{commondesktop}\{#OldName}.lnk'));
  DelTree(ExpandConstant('{userprograms}\{#OldName}'), True, True, True);
  DelTree(ExpandConstant('{commonprograms}\{#OldName}'), True, True, True);
  RemoveDir(ExpandConstant('{autopf}\{#OldName}')); // only if empty
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then Exit;
  MoveOldSettings;
  RemoveOldShortcuts;
  // The old name's entries are never wanted any more; the new one takes their place.
  RegDeleteValue(HKCU, '{#RunKey}', '{#OldRunValue}');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\AppUserModelId\CreativeStageArc');
  if WizardSilent then
  begin
    // No tasks page was shown: keep start-at-sign-in exactly as it was before setup ran, now pointing at this install.
    if StartedAtSignIn then
      RegWriteStringValue(HKCU, '{#RunKey}', '{#RunValue}', '"' + ExpandConstant('{app}\{#AppExe}') + '" --tray')
    else
      RegDeleteValue(HKCU, '{#RunKey}', '{#RunValue}');
  end
  else if not WizardIsTaskSelected('startup') then
    // Unticked: make sure no entry is left, including one pointing at a removed older copy.
    RegDeleteValue(HKCU, '{#RunKey}', '{#RunValue}');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    // The app may have added itself to startup from its own Settings page.
    RegDeleteValue(HKCU, '{#RunKey}', '{#RunValue}');
    // The app ID Windows uses to show the app's toast notifications.
    RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\AppUserModelId\{#AppName}');
    // Native files a single-file .NET app unpacks to %TEMP%: only a cache, always safe to remove.
    DelTree(AddBackslash(GetEnv('TEMP')) + '.net\{#AppName}', True, True, True);
    // Silent uninstalls keep the settings (the default answer is No).
    if SuppressibleMsgBox('Also delete your {#AppName} settings (EQ, devices, volume)?',
              mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      DelTree(ExpandConstant('{localappdata}\{#AppName}'), True, True, True);
  end;
end;
