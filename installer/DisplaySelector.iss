; Display Selector installer script (Inno Setup 6).
; Unsigned on purpose: there is no SignTool directive here.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#ifndef VersionInfoVersion
  #define VersionInfoVersion "1.0.0.0"
#endif

[Setup]
AppId={{400D4B6D-077C-48FB-A9D6-7CA9B2B2A394}
AppName=Display Selector
AppVersion={#AppVersion}
AppVerName=Display Selector {#AppVersion}
AppPublisher=Display Selector
DefaultDirName={localappdata}\Programs\Display Selector
DefaultGroupName=Display Selector
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts\installer
OutputBaseFilename=DisplaySelectorSetup
SetupIconFile=..\src\DisplaySelector.App\Assets\app.ico
UninstallDisplayIcon={app}\DisplaySelector.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#VersionInfoVersion}
VersionInfoProductName=Display Selector
VersionInfoDescription=Display Selector Setup

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "startwithwindows"; Description: "Start Display Selector when I sign in"; GroupDescription: "Startup:"; Flags: unchecked

[Files]
Source: "..\artifacts\publish\DisplaySelector.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Display Selector"; Filename: "{app}\DisplaySelector.exe"; Comment: "Switch external monitor inputs"
Name: "{group}\{cm:UninstallProgram,Display Selector}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Display Selector"; Filename: "{app}\DisplaySelector.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "DisplaySelector"; ValueData: """{app}\DisplaySelector.exe"""; Flags: uninsdeletevalue; Tasks: startwithwindows

[Run]
Filename: "{app}\DisplaySelector.exe"; Description: "{cm:LaunchProgram,Display Selector}"; Flags: nowait postinstall skipifsilent

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if CheckForMutexes('Local\DisplaySelector.SingleInstance') then
    Result := 'Display Selector is currently running. Exit it from the tray icon menu (right-click the tray icon, choose Exit), then run Setup again.'
  else
    Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  RemoveData: Integer;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'DisplaySelector');
    if not UninstallSilent then
    begin
      RemoveData := MsgBox('Do you also want to remove Display Selector saved settings and logs?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2);
      if RemoveData = IDYES then
      begin
        DelTree(ExpandConstant('{userappdata}\DisplaySelector'), True, True, True);
        DelTree(ExpandConstant('{localappdata}\DisplaySelector'), True, True, True);
      end;
    end;
  end;
end;
