; Leonida Editor installer (Inno Setup 6).
; Per-user install: no administrator rights, nothing written outside the user's profile.
; Built by build/build.ps1, which passes AppVersion, SourceDir and OutputDir.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\..\out\LeonidaEditor"
#endif
#ifndef OutputDir
  #define OutputDir "..\..\out\dist"
#endif

[Setup]
; A fixed AppId keeps upgrades and uninstall working across versions. Never change it.
AppId={{6C1E3B1D-5E7A-4C55-9F0B-4E2A7D2C9A41}
AppName=Leonida Editor
AppVersion={#AppVersion}
AppVerName=Leonida Editor {#AppVersion}
AppPublisher=Leonida Editor contributors
AppPublisherURL=https://github.com/M4TDOA/LeonidaEditor
AppComments=GTA VI save editor for Xbox and PS5. Unofficial Windows app for the Save Garage engine. GPL-3.0.
DefaultDirName={localappdata}\Programs\LeonidaEditor
DefaultGroupName=Leonida Editor
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
LicenseFile={#SourceDir}\LICENSE.txt
OutputDir={#OutputDir}
OutputBaseFilename=LeonidaEditor-{#AppVersion}-windows-x64-setup
SetupIconFile=..\..\src\LeonidaEditor\Assets\app.ico
UninstallDisplayIcon={app}\LeonidaEditor.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
; Keeps the engine's own data (downloads, backups) on uninstall: those are the user's saves.
UninstallDisplayName=Leonida Editor (GTA VI save editor)

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; Remove the previous engine before copying the new one, so no stale module stays behind.
Type: filesandordirs; Name: "{app}\engine"
Type: filesandordirs; Name: "{app}\python"

[Icons]
Name: "{autoprograms}\Leonida Editor"; Filename: "{app}\LeonidaEditor.exe"
Name: "{autodesktop}\Leonida Editor"; Filename: "{app}\LeonidaEditor.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\LeonidaEditor.exe"; Description: "{cm:LaunchProgram,Leonida Editor}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; The browser cache left by versions 1.0.x (which had a built-in editor); saves and backups in engine-data are kept.
Type: filesandordirs; Name: "{localappdata}\LeonidaEditor\webview"
