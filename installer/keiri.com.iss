#define AppName "keiri.com"
#define AppVersion GetEnv("GITHUB_REF_NAME")
#define AppPublisher "Altice-kun"

[Setup]
AppId={{C5DB6A67-0E3C-4C90-93EA-91E7C4E7B621}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\keiri.com
DefaultGroupName=keiri.com
OutputDir=..\Output
OutputBaseFilename=keiri.com-Setup-{#AppVersion}
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=lowest
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\KeiriCom.exe

[Files]
Source: "..\publish\win-x64\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\keiri.com"; Filename: "{app}\KeiriCom.exe"
Name: "{autodesktop}\keiri.com"; Filename: "{app}\KeiriCom.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "デスクトップにショートカットを作成"; GroupDescription: "追加アイコン:"
