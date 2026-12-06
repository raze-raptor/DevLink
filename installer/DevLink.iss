; DevLink installer (Inno Setup 6). Built by build.ps1: ISCC /DAppVersion=x.y.z /DSourceDir=... /DOutputDir=...
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\DevLink"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts"
#endif

[Setup]
AppId={{6C1E2B6E-6F0B-4C55-9F49-2B0D6E2E7A11}
AppName=DevLink
AppVersion={#AppVersion}
AppVerName=DevLink {#AppVersion}
AppPublisher=DevLink contributors
AppPublisherURL=https://github.com/raze-raptor/DevLink
AppSupportURL=https://github.com/raze-raptor/DevLink/issues
AppUpdatesURL=https://github.com/raze-raptor/DevLink/releases
DefaultDirName={autopf}\DevLink
DefaultGroupName=DevLink
DisableProgramGroupPage=yes
; Per-user install by default: no administrator rights needed. Users may choose all-users in the dialog.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir={#OutputDir}
OutputBaseFilename=DevLink-{#AppVersion}-win-x64-setup
SetupIconFile=..\assets\devlink.ico
UninstallDisplayIcon={app}\DevLink.exe
UninstallDisplayName=DevLink
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
LicenseFile=..\LICENSE
VersionInfoVersion={#AppVersion}
VersionInfoProductName=DevLink
VersionInfoDescription=DevLink Setup
CloseApplications=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\DevLink"; Filename: "{app}\DevLink.exe"
Name: "{autodesktop}\DevLink"; Filename: "{app}\DevLink.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\DevLink.exe"; Description: "{cm:LaunchProgram,DevLink}"; Flags: nowait postinstall skipifsilent

; User settings in %APPDATA%\DevLink are intentionally kept on uninstall (saved console connection).
