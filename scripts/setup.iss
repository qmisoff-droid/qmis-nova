[Setup]
SetupIconFile=..\src\NovaOS.App\Assets\Nova.ico
#ifdef Isolated
CreateUninstallRegKey=no
UsePreviousAppDir=no
UsePreviousTasks=no
OutputDir=..\artifacts\validation
#else
OutputDir=..\artifacts\release
#endif
AppId=NOVA.OS.Toolkit
AppName=NOVA OS Toolkit
AppVersion=1.0.0-rc.1
DefaultDirName={localappdata}\Programs\NOVA OS Toolkit
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputBaseFilename=NOVA-1.0.0-rc.1-Setup-x64
Compression=lzma2/fast
SolidCompression=yes
UninstallDisplayIcon={app}\NovaOS.App.exe
WizardStyle=modern
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
[Files]
Source: "..\artifacts\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
[Icons]
#ifndef Isolated
Name: "{autoprograms}\NOVA OS Toolkit"; Filename: "{app}\NovaOS.App.exe"; WorkingDir: "{app}"; IconFilename: "{app}\Assets\Nova.ico"; IconIndex: 0
#define DesktopRoot "{userdesktop}"
#else
#define DesktopRoot "{app}\Test Desktop"
#endif
Name: "{#DesktopRoot}\NOVA OS Toolkit"; Filename: "{app}\NovaOS.App.exe"; WorkingDir: "{app}"; IconFilename: "{app}\Assets\Nova.ico"; IconIndex: 0; Tasks: desktopicon

#ifndef Isolated
[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value: String;
  Key: String;
begin
  Key := 'Software\Microsoft\Windows\CurrentVersion\Run';
  if CurUninstallStep = usUninstall then
    if RegQueryStringValue(HKCU, Key, 'NovaOS.Toolkit', Value) then
      if Value = '"' + ExpandConstant('{app}\NovaOS.App.exe') + '"' then
        RegDeleteValue(HKCU, Key, 'NovaOS.Toolkit');
end;
#endif
