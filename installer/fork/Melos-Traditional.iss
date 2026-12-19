#ifndef PayloadDir
  #error PayloadDir is required
#endif
#ifndef OutDir
  #error OutDir is required
#endif
#ifndef ForkVersion
  #error ForkVersion is required
#endif
[Setup]
AppId={{3B5665B1-5C41-434A-901C-8F63A79CAB1D}
AppName=Melos Traditional
AppVersion={#ForkVersion}
AppPublisher=Melos Traditional community fork
AppPublisherURL=https://github.com/ihangchou/melos-traditional
DefaultDirName={localappdata}\Programs\Melos-Traditional
DefaultGroupName=Melos Traditional
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutDir}
OutputBaseFilename=Melos-Traditional-Setup-win-x64
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\..\src\AFMediaBar\Assets\icon_dark.ico
UninstallDisplayIcon={app}\AFMediaBar.exe
Uninstallable=not IsVerification
CreateUninstallRegKey=not IsVerification
CloseApplications=no
RestartApplications=no
LicenseFile=..\..\COPYING
[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "followapple"; Description: "Start Melos with Apple Music when I sign in"; Flags: unchecked
[Icons]
Name: "{userprograms}\Melos Traditional"; Filename: "{app}\AFMediaBar.exe"; WorkingDir: "{app}"; Check: not IsVerification
Name: "{userdesktop}\Melos Traditional"; Filename: "{app}\AFMediaBar.exe"; WorkingDir: "{app}"; Tasks: desktopicon; Check: not IsVerification
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "MelosAppleMusicFollower"; ValueData: """{app}\MelosAppleMusicFollower.exe"""; Flags: uninsdeletevalue; Tasks: followapple; Check: not IsVerification
[Run]
Filename: "{app}\MelosAppleMusicFollower.exe"; WorkingDir: "{app}"; Flags: nowait runhidden; Tasks: followapple; Check: not IsVerification
Filename: "{app}\AFMediaBar.exe"; WorkingDir: "{app}"; Description: "Launch Melos Traditional"; Flags: nowait postinstall skipifsilent; Check: not IsVerification
[Code]
function IsVerification: Boolean;
begin
  Result := ExpandConstant('{param:VERIFY|0}') = '1';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and not IsVerification and IsTaskSelected('followapple') then
    SaveStringToFile(ExpandConstant('{app}\follow-apple-music.enabled'), '', False);
end;
