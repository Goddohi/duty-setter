#define AppVersion "1.0.0"
[Setup]
AppId=DutySetter.Step1
AppName=근무표
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\근무표
DefaultGroupName=근무표
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=output
OutputBaseFilename=DutySetter-Setup
Compression=lzma2
SolidCompression=yes
UninstallDisplayIcon={app}\DutySetter.App.exe
[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
[Files]
Source: "..\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\근무표"; Filename: "{app}\DutySetter.App.exe"
[InstallDelete]
Type: files; Name: "{group}\Duty Setter Step 1.lnk"
