#ifndef PublishDir
  #define PublishDir AddBackslash(SourcePath) + "..\publish\win-x64"
#endif
#define PackageVersion GetVersionNumbersString(AddBackslash(PublishDir) + "DutySetter.App.exe")
#if TypeOf(PackageVersion) != TYPE_STRING
  #error Publish the Release win-x64 app before building the installer.
#endif
#if Copy(PackageVersion, Len(PackageVersion) - 1) != ".0"
  #error The fourth component of DutySetter.App file version must be zero.
#endif
#define AppVersion Copy(PackageVersion, 1, Len(PackageVersion) - 2)
[Setup]
AppId=DutySetter.Step1
AppName=근무표
AppVersion={#AppVersion}
VersionInfoVersion={#PackageVersion}
VersionInfoProductVersion={#AppVersion}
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
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\근무표"; Filename: "{app}\DutySetter.App.exe"
[InstallDelete]
Type: files; Name: "{group}\Duty Setter Step 1.lnk"
