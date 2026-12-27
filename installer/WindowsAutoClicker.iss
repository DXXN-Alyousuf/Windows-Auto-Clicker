; Inno Setup script. Build: iscc /DAppVersion=1.0.0 installer\WindowsAutoClicker.iss
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#define AppName "Windows Auto Clicker"
#define AppExe "WindowsAutoClicker.exe"

[Setup]
AppId={{6F1B0C3A-8E4D-4B7E-9A52-2C7D1E5F9A10}
AppName={#AppName}
AppVersion={#AppVersion}
; Per-user install: no administrator prompt.
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\publish
OutputBaseFilename=WindowsAutoClicker-Setup
UninstallDisplayIcon={app}\{#AppExe}
WizardStyle=modern

[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "..\publish\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
