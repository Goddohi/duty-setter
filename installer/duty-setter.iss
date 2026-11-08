#define AppVersion "0.1.0"
[Setup]
AppId=DutySetter.Step1
AppName=Duty Setter Step 1
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\근무표-Step1
DefaultGroupName=Duty Setter Step 1
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=output
OutputBaseFilename=DutySetter-Step1-Setup
Compression=lzma2
SolidCompression=yes
UninstallDisplayIcon={app}\DutySetter.App.exe
[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
[Files]
Source: "..\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\Duty Setter Step 1"; Filename: "{app}\DutySetter.App.exe"
