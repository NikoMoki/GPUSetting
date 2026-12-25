; GPUSetting Installer Script for Inno Setup Compiler
; http://www.jrsoftware.org/isinfo.php

#define MyAppName "GPUSetting"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "GPUSetting"
#define MyAppURL "https://github.com/NikoMoki/GPUSetting"
#define MyAppExeName "Companion.API.exe"

[Setup]
AppId={{{A1B2C3D4-E5F6-7890-ABCD-1234567890AB}}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={pf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
LicenseFile=../LICENSE
InfoBeforeFile=../docs/INFO_BEFORE.txt
OutputDir=..\output
OutputBaseFilename=GPUSetting-Setup-1.0.0
Compression=lzma
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
ChangesAssociations=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "quicklaunchicon"; Description: "{cm:CreateQuickLaunchIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Companion application (published self-contained .NET app)
Source: "..\companion\Companion.API\bin\Release\net10.0-windows\win-x64\publish\*"; DestDir: "{app}"; Flags: ignoresubdirrecurse
; Frontend static build
Source: "..\frontend\dist\*"; DestDir: "{app}\frontend"; Flags: ignoresubdirrecurse

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(#MyAppName, "&", "&&")}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesanddirs; Name: "{app}"

[Code]
function InitializeSetup(): Boolean;
begin
  Result := True;
end;
