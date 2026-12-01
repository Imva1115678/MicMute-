#ifndef AppVersion
#define AppVersion "1.0.0"
#endif
[Setup]
AppId={{F926E379-4D74-45CD-9F6D-94CC156C9589}
AppName=MicMute
AppVersion={#AppVersion}
AppPublisher=MicMute
DefaultDirName={localappdata}\Programs\MicMute
DefaultGroupName=MicMute
PrivilegesRequired=lowest
OutputDir=..\artifacts
OutputBaseFilename=MicMute-Setup
SetupIconFile=..\src\MicMute\Assets\MicMute.ico
UninstallDisplayIcon={app}\MicMute.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: desktopicon; Description: "Создать ярлык на рабочем столе"; Flags: checkedonce
[Files]
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\MicMute"; Filename: "{app}\MicMute.exe"
Name: "{autodesktop}\MicMute"; Filename: "{app}\MicMute.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\MicMute.exe"; Description: "Запустить MicMute"; Flags: nowait postinstall skipifsilent
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "MicMute"; Flags: uninsdeletevalue
