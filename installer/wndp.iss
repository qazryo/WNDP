#ifndef AppVersion
  #define AppVersion "6.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\app"
#endif

[Setup]
AppId={{7B1C0E52-9A4D-4E8B-A1F3-5D2C6E90B7A4}
AppName=WNDP - Diagnostic Panel
AppVersion={#AppVersion}
AppPublisher=Xudayar & qaZRyo
DefaultDirName={autopf}\WNDP
DefaultGroupName=WNDP
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
SetupIconFile=..\src\WNDP\Assets\wndp.ico
UninstallDisplayIcon={app}\WNDP.exe
OutputDir=..\dist
OutputBaseFilename=WNDP-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
; Program Files by default: a tool that is often run elevated should not live in a user-writable folder.
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=commandline dialog
CloseApplications=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion

[Icons]
Name: "{group}\WNDP - Diagnostic Panel"; Filename: "{app}\WNDP.exe"
Name: "{autodesktop}\WNDP - Diagnostic Panel"; Filename: "{app}\WNDP.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\WNDP.exe"; Description: "{cm:LaunchProgram,WNDP}"; Flags: nowait postinstall skipifsilent
