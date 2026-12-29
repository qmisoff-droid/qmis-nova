[Setup]
AppId=NOVA.OS.Toolkit
AppName=NOVA OS Toolkit
AppVersion=1.0.0-rc.1
DefaultDirName={localappdata}\Programs\NOVA OS Toolkit
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\artifacts\release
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
[Icons]
Name: "{autoprograms}\NOVA OS Toolkit"; Filename: "{app}\NovaOS.App.exe"
