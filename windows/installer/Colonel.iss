; Inno Setup script for Colonel's installer. scripts/release.ps1 runs it with
;   /DVersion=x.y.z /DSource=<the published app>
; It installs for the current user only, so it needs no administrator password.

#ifndef Version
  #define Version "0.0.0"
#endif
#ifndef Source
  #define Source "..\dist\app"
#endif

[Setup]
AppId={{8A6D7207-98F9-4F93-9293-AAE172043D15}
AppName=Colonel
AppVersion={#Version}
AppVerName=Colonel {#Version}
AppPublisher=Colonel contributors
AppPublisherURL=https://github.com/ak-tr/colonel
AppSupportURL=https://github.com/ak-tr/colonel/issues
DefaultDirName={localappdata}\Programs\Colonel
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
; x64 runs on Arm PCs too, through Windows 11's emulation.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Windows 10 version 1809, the oldest the Windows App SDK supports.
MinVersion=10.0.17763
OutputDir=..\dist
OutputBaseFilename=Colonel-{#Version}-Setup
SetupIconFile=..\Colonel\Assets\Colonel.ico
; Colonel's icon in the corner of each page, instead of Inno Setup's box.
WizardSmallImageFile=..\Colonel\Assets\Colonel.png
UninstallDisplayIcon={app}\Colonel.exe
UninstallDisplayName=Colonel
WizardStyle=modern
WizardSizePercent=100
Compression=lzma2/max
SolidCompression=yes
; Colonel is stopped below, before its files are replaced.
CloseApplications=no

[Tasks]
Name: startup; Description: "Open Colonel when I sign in to Windows"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\Colonel"; Filename: "{app}\Colonel.exe"

[Registry]
; The same entry Colonel's own Open at login switch makes (Startup.cs).
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Colonel"; \
    ValueData: """{app}\Colonel.exe"" --background"; Tasks: startup

[Run]
Filename: "{app}\Colonel.exe"; Description: "Open Colonel"; Flags: nowait postinstall

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/f /im Colonel.exe"; Flags: runhidden; RunOnceId: "StopColonel"

[UninstallDelete]
; Settings and the emoji pictures drawn for this PC.
Type: filesandordirs; Name: "{localappdata}\Colonel"

[Code]
procedure StopColonel;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im Colonel.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopColonel; // an update replaces the running copy
  Result := '';
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step = usPostUninstall then
  begin
    // Open at login may have been turned on from Colonel's settings rather than here.
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Colonel');
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run', 'Colonel');
  end;
end;
