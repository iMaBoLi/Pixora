; Built by .github/workflows/release.yml:  ISCC /DAppVersion=0.1.0 installer\pixora.iss
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif

[Setup]
AppId={{8B0F5B0E-6C1B-4C7A-9E2A-5F1D6C3A7B21}
AppName=Pixora
AppVersion={#AppVersion}
AppPublisher=iMaBoLi
AppPublisherURL=https://github.com/iMaBoLi/Pixora
DefaultDirName={localappdata}\Programs\Pixora
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
AppMutex=Pixora.SingleInstance
OutputDir=..\dist
OutputBaseFilename=Pixora-{#AppVersion}-setup
SetupIconFile=..\src\Pixora\Assets\pixora.ico
UninstallDisplayIcon={app}\Pixora.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\Pixora"; Filename: "{app}\Pixora.exe"
Name: "{autodesktop}\Pixora"; Filename: "{app}\Pixora.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Registry]
; The app creates this value itself; the uninstaller removes it.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Pixora"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\Pixora.exe"; Description: "{cm:LaunchProgram,Pixora}"; Flags: nowait postinstall skipifsilent
