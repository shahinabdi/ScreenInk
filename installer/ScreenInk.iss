#ifndef AppVersion
  #define AppVersion "1.0.2"
#endif

[Setup]
AppId={{A7CE6E8D-2B41-4F91-A3C2-91BB3B7A02DE}
AppName=ScreenInk
AppVersion={#AppVersion}
AppPublisher=Shahin ABDI
AppPublisherURL=https://github.com/shahinabdi
DefaultDirName={localappdata}\Programs\ScreenInk
DefaultGroupName=ScreenInk
UninstallDisplayIcon={app}\ScreenInk.exe
OutputDir=..\dist
OutputBaseFilename=ScreenInk-Setup-{#AppVersion}
SetupIconFile=..\src\icon.ico
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "..\dist\ScreenInk.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\ScreenInk"; Filename: "{app}\ScreenInk.exe"
Name: "{autodesktop}\ScreenInk"; Filename: "{app}\ScreenInk.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Run]
Filename: "{app}\ScreenInk.exe"; Description: "Launch ScreenInk"; Flags: nowait postinstall skipifsilent
