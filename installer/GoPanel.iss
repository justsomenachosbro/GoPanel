#define AppVer "2.7"
#define AppHash GetSHA256OfFile(AddBackslash(SourcePath) + "..\build\GoPanel.exe")
#ifdef TestBuild
  #define MenuRoot "{app}\Menu"
  #define DesktopRoot "{app}\Desktop"
#else
  #define MenuRoot "{userprograms}"
  #define DesktopRoot "{userdesktop}"
#endif

[Setup]
AppId=GoPanel.LegionGoS
AppName=Go Panel
AppVersion={#AppVer}
AppVerName=Go Panel {#AppVer}
AppPublisher=Nachoguy
VersionInfoCompany=Nachoguy
VersionInfoVersion={#AppVer}.0.0
VersionInfoDescription=Go Panel Setup
DefaultDirName={localappdata}\Programs\Go Panel
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableReadyPage=no
LicenseFile=..\LICENSE.txt
WizardStyle=modern dark
WizardImageFile=side.png
WizardSmallImageFile=mark.png
SetupIconFile=GoPanel.ico
UninstallDisplayIcon={app}\GoPanel.ico
UninstallDisplayName=Go Panel {#AppVer}
OutputDir=..\build
OutputBaseFilename=GoPanel-Setup-{#AppVer}-Nachoguy
Compression=lzma2
SolidCompression=yes
CloseApplications=no
RestartApplications=no
#ifdef TestBuild
CreateUninstallRegKey=no
UsePreviousAppDir=no
#endif

[Messages]
WelcomeLabel1=Set up Go Panel {#AppVer}
LicenseLabel=Please read the MIT License for Go Panel before continuing.
FinishedHeadingLabel=Go Panel is ready

[Files]
Source: "..\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\GoPanel.exe"; DestDir: "{app}"; Flags: ignoreversion; Check: InstallApp
Source: "GoPanel.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "QuickStart.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{#MenuRoot}\Go Panel"; Filename: "{code:LaunchFile}"; Parameters: "/open"; WorkingDir: "{code:LaunchFolder}"; IconFilename: "{app}\GoPanel.ico"
Name: "{#DesktopRoot}\Go Panel"; Filename: "{code:LaunchFile}"; Parameters: "/open"; WorkingDir: "{code:LaunchFolder}"; IconFilename: "{app}\GoPanel.ico"; Check: DesktopChosen

[Run]
Filename: "{code:LaunchFile}"; Parameters: "/open"; WorkingDir: "{code:LaunchFolder}"; Description: "Launch Go Panel"; Flags: postinstall nowait skipifsilent; Check: CanStart

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  GoMutex = 'Local\GoPanel_83N6';
var
  Existing: String;
  Options: TInputOptionWizardPage;
  SetupResult: String;

function InitializeSetup: Boolean;
begin
  Result := (not WizardSilent) or (ExpandConstant('{param:AcceptLicense|no}') = 'yes');
  if not Result then Log('Unattended setup requires /AcceptLicense=yes. Startup changes require the interactive wizard.');
end;

function DesktopChosen: Boolean;
begin
  Result := Options.Values[1];
end;

function Consent(OptIn, Accepted, Silent: Boolean): Boolean;
begin
  Result := OptIn and Accepted and (not Silent);
end;

function StartupChosen: Boolean;
begin
  Result := Consent(Options.Values[0], WizardForm.LicenseAcceptedRadio.Checked, WizardSilent);
end;

function SameBuild(const Path: String): Boolean;
begin
  Result := False;
  if (Length(Path) < 4) or (Copy(Path, 2, 2) <> ':\') or
     (CompareText(ExtractFileName(Path), 'GoPanel.exe') <> 0) then Exit;
  try
    if FileExists(Path) then
      Result := CompareText(GetSHA256OfFile(Path), '{#AppHash}') = 0;
  except
    Log('Could not verify the scheduled application.');
  end;
end;

function TaskProgram: String;
var
  Scheduler, Root, Job, Actions, First, Doc, Nodes, Node: Variant;
  Candidate: String;
begin
  Result := '';
  try
    Scheduler := CreateOleObject('Schedule.Service');
    Scheduler.Connect();
    Root := Scheduler.GetFolder('\');
    Job := Root.GetTask('GoPanel');
    Actions := Job.Definition.Actions;
    if Actions.Count = 1 then begin
      First := Actions.Item(1);
      Candidate := First.Path;
      Result := RemoveQuotes(Trim(Candidate));
    end;
    Exit;
  except
    Log('Task service lookup unavailable. Checking the local task definition.');
  end;
  try
    Doc := CreateOleObject('Msxml2.DOMDocument.6.0');
    Doc.async := False;
    Doc.resolveExternals := False;
    Doc.validateOnParse := False;
    Doc.setProperty('ProhibitDTD', True);
    { The 32-bit XML reader needs the native Task Scheduler directory. }
    if Doc.load(ExpandConstant('{sysnative}\Tasks\GoPanel')) then begin
      Nodes := Doc.selectNodes('/*[local-name()="Task"]/*[local-name()="Actions"]/*[local-name()="Exec"]/*[local-name()="Command"]');
      if Nodes.length = 1 then begin
        Node := Nodes.item(0);
        Candidate := Node.text;
        Result := RemoveQuotes(Trim(Candidate));
        Log('Read task command from the local definition.');
      end;
    end else Log('Task XML is unavailable.');
  except
    Log('No readable GoPanel task definition.');
  end;
end;

function InstalledPath: String;
begin
  Result := ExpandConstant('{app}\GoPanel.exe');
end;

function LaunchFile(Param: String): String;
begin
  if Existing <> '' then Result := Existing
  else Result := InstalledPath;
end;

function LaunchFolder(Param: String): String;
begin
  Result := ExtractFileDir(LaunchFile(''));
end;

function InstallApp: Boolean;
begin
  Result := Existing = '';
end;

function CanStart: Boolean;
begin
  Result := (not CheckForMutexes(GoMutex)) and SameBuild(LaunchFile(''));
end;

procedure InitializeWizard;
var
  Candidate: String;
begin
  Options := CreateInputOptionPage(wpLicense, 'Startup and shortcuts',
    'Choose how Go Panel opens on this PC.',
    'Setup can create or update the GoPanel task for your account and remove a duplicate startup entry. Leave the box clear to keep your current startup settings.',
    False, False);
  Options.Add('Allow Go Panel to start at sign-in using Task Scheduler');
  Options.Add('Add a desktop shortcut');
  Options.Values[0] := False;
  Options.Values[1] := False;
  SetupResult := '';
  Existing := '';
#ifdef TestBuild
  if Options.Values[0] or DesktopChosen or StartupChosen or
     Consent(False, True, False) or Consent(True, False, False) or
     Consent(True, True, True) or (not Consent(True, True, False)) then
    RaiseException('Startup permission check failed.');
  Log('Consent checks passed.');
  Candidate := ExpandConstant('{param:Existing|detect}');
  if Candidate = 'detect' then Candidate := TaskProgram;
#else
  Candidate := TaskProgram;
#endif
  if SameBuild(Candidate) and (CompareText(Candidate, AddBackslash(WizardDirValue) + 'GoPanel.exe') <> 0) then
    Existing := Candidate;
  if Existing <> '' then begin
    Log('Mode: reuse verified scheduled copy.');
    WizardForm.WelcomeLabel2.Caption :=
      'Your Windows task already points to Go Panel 2.7. Setup will add shortcuts to this copy.' + #13#10#13#10 +
      Existing + #13#10#13#10 +
      'Keep this file in place. Uninstalling later will leave your original app, scheduled task and settings intact.';
  end else begin
    Log('Mode: install for current user.');
    WizardForm.WelcomeLabel2.Caption :=
      'Control your Windows apps and customize the Y1 and Y2 buttons on your Legion Go S.' + #13#10#13#10 +
      'Setup installs Go Panel for your Windows account and keeps your saved mappings.' + #13#10#13#10 +
      'On a new device, follow the button test when you first open Go Panel.';
  end;
end;

function UpdateReadyMemo(Space, NewLine, MemoUser, MemoDir, MemoType, MemoComponents,
    MemoGroup, MemoTasks: String): String;
begin
  Result := 'Go Panel {#AppVer}  /  Nachoguy' + NewLine + LaunchFile('') + NewLine + NewLine;
  if StartupChosen then
    Result := Result + 'Task Scheduler will start Go Panel when you sign in.' + NewLine
  else
    Result := Result + 'Existing startup settings will stay as they are.' + NewLine;
  Result := Result + 'Setup will add a Start menu shortcut.';
  if DesktopChosen then Result := Result + ' A desktop shortcut will also be added.';
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if Existing <> '' then begin
    if not SameBuild(Existing) then
      Result := 'The scheduled copy changed. Close setup and try again.';
  end else if (FileExists(InstalledPath) or StartupChosen) and CheckForMutexes(GoMutex) then
    Result := 'Right-click Go Panel in the system tray, choose Exit, then try again.';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
begin
  if CurStep <> ssPostInstall then Exit;
  if not StartupChosen then begin
    Log('Startup permission off. No changes to startup.');
    Exit;
  end;
#ifdef TestBuild
  Log('Test build cannot register a task.');
#else
  Code := -1;
  if SameBuild(LaunchFile('')) then
    if not Exec(LaunchFile(''), '/setup-startup', LaunchFolder(''), SW_HIDE, ewWaitUntilTerminated, Code) then
      Code := -1;
  Log(Format('Go Panel startup result %d', [Code]));
  case Code of
    0: SetupResult := 'Task Scheduler will open Go Panel at sign-in. Your button settings are saved separately.';
    2: SetupResult := 'Go Panel was installed. The existing task has different settings or belongs to another app. Setup left it alone.';
    4: SetupResult := 'The task is ready. A duplicate startup entry could not be removed. Check Windows Startup Apps for Go Panel.';
  else
    SetupResult := 'Go Panel was installed. Windows could not confirm automatic startup. Check the GoPanel task in Task Scheduler.';
  end;
  if Code <> 0 then MsgBox(SetupResult, mbInformation, MB_OK);
#endif
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpFinished then begin
    if SetupResult <> '' then
      WizardForm.FinishedLabel.Caption := SetupResult
    else if CheckForMutexes(GoMutex) then
      WizardForm.FinishedLabel.Caption := 'Go Panel is already running. Press Ctrl + Alt + F10 and open Buttons to set up Y1 and Y2.'
    else if FileExists(ExpandConstant('{localappdata}\GoPanel\profile.txt')) then
      WizardForm.FinishedLabel.Caption := 'Go Panel kept your saved settings. Open the Buttons tab to choose actions for Y1 and Y2.'
    else
      WizardForm.FinishedLabel.Caption := 'Launch Go Panel and follow the four-button test twice. Choose Save and enable when both passes match.';
  end;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  if FileExists(InstalledPath) and CheckForMutexes(GoMutex) then begin
    SuppressibleMsgBox('Right-click Go Panel in the system tray and choose Exit. Then run Uninstall again.', mbInformation, MB_OK, IDOK);
    Result := False;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Entry: String;
  Code: Integer;
begin
#ifndef TestBuild
  if (CurUninstallStep = usUninstall) and SameBuild(InstalledPath) then begin
    if CompareText(TaskProgram, InstalledPath) = 0 then begin
      Code := -1;
      if not Exec(InstalledPath, '/remove-startup', ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, Code) then
        Code := -1;
      if Code <> 0 then
        SuppressibleMsgBox('Windows could not clean up the GoPanel sign-in task. Check Task Scheduler after uninstalling.', mbInformation, MB_OK, IDOK);
    end;
    if RegQueryStringValue(HKCU, RunKey, 'GoPanel', Entry) then
      if CompareText(RemoveQuotes(Trim(Entry)), InstalledPath) = 0 then
        RegDeleteValue(HKCU, RunKey, 'GoPanel');
  end;
#endif
end;

