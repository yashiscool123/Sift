; Sift Windows installer script for Inno Setup 6.
; Build inputs are produced by scripts/build-installer.ps1 into ..\build\sift-win.
#define MyAppName "Sift"
#ifndef MyAppVersion
#define MyAppVersion "0.5.4"
#endif
#define MyAppPublisher "Sift"
#define MyAppExeName "Sift.exe"

[Setup]
AppId={{7E3F4C2A-9B1D-4D6E-8F4A-5C6B7D8E9F10}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\Sift
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\build\installer
OutputBaseFilename=SiftSetup-{#MyAppVersion}
SetupIconFile=..\src\Sift.Desktop\Assets\sift.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"

[Files]
Source: "..\build\sift-win\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\Sift.Admin.exe"; Parameters: "service-uninstall"; Flags: runhidden waituntilterminated; RunOnceId: "SiftServiceRestoreDns"
Filename: "{app}\Sift.Admin.exe"; Parameters: "vpn-catalog-task-uninstall"; Flags: runhidden waituntilterminated; RunOnceId: "SiftVpnCatalogTaskRemove"

[UninstallDelete]
Type: filesandordirs; Name: "{commonappdata}\Sift"
