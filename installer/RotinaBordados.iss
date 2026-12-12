; RotinaBordados Studio Pro — Inno Setup 6 Premium Installer Script (Upgrade-Ready)
#define MyAppName "RotinaBordados Studio Pro"
#ifndef MyAppVersion
  #define MyAppVersion "1.1.0"
#endif
#define MyAppPublisher "RotinaBordados"
#define MyAppExeName "RotinaBordados.App.exe"
#define MyAppAssocName "Projeto RotinaBordados"
#define MyAppAssocExt ".rbd"
#define MyAppAssocKey StringChange(MyAppAssocName, " ", "") + MyAppAssocExt

[Setup]
; Fixed AppId guarantees seamless in-place upgrades over previous versions without duplicate entries
AppId={{9F8B3E2A-4D7C-4B21-A1E9-72C84F11B501}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\RotinaBordados
DefaultGroupName={#MyAppName}
UsePreviousAppDir=yes
UsePreviousTasks=yes
CloseApplications=yes
CloseApplicationsFilter=*.exe,*.dll
RestartApplications=yes
ChangesAssociations=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\artifacts\installer
OutputBaseFilename=RotinaBordados_StudioPro_Setup_{#MyAppVersion}
SetupIconFile=..\assets\rotinabordados.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
WizardStyle=modern
WizardImageFile=..\assets\installer_sidebar.bmp
WizardSmallImageFile=..\assets\installer_small.bmp
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "portuguese"; MessagesFile: "compiler:Languages\Portuguese.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "assoc_rbd"; Description: "Associar ficheiros de projeto .RBD ao RotinaBordados Studio Pro"; GroupDescription: "Associações de Ficheiros:"
Name: "assoc_dst"; Description: "Associar ficheiros de máquina Tajima .DST ao RotinaBordados Studio Pro"; GroupDescription: "Associações de Ficheiros:"; Flags: unchecked

[Files]
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Registry]
; File association for .rbd
Root: HKA; Subkey: "Software\Classes\{#MyAppAssocExt}\OpenWithProgids"; ValueType: string; ValueName: "{#MyAppAssocKey}"; ValueData: ""; Flags: uninsdeletevalue; Tasks: assoc_rbd
Root: HKA; Subkey: "Software\Classes\{#MyAppAssocKey}"; ValueType: string; ValueName: ""; ValueData: "{#MyAppAssocName}"; Flags: uninsdeletekey; Tasks: assoc_rbd
Root: HKA; Subkey: "Software\Classes\{#MyAppAssocKey}\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\assets\rotinabordados.ico,0"; Tasks: assoc_rbd
Root: HKA; Subkey: "Software\Classes\{#MyAppAssocKey}\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Tasks: assoc_rbd

; Optional file association for .dst
Root: HKA; Subkey: "Software\Classes\.dst\OpenWithProgids"; ValueType: string; ValueName: "RotinaBordados.DST"; ValueData: ""; Flags: uninsdeletevalue; Tasks: assoc_dst
Root: HKA; Subkey: "Software\Classes\RotinaBordados.DST"; ValueType: string; ValueName: ""; ValueData: "Ficheiro de Bordado Tajima (.DST)"; Flags: uninsdeletekey; Tasks: assoc_dst
Root: HKA; Subkey: "Software\Classes\RotinaBordados.DST\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\assets\rotinabordados.ico,0"; Tasks: assoc_dst
Root: HKA; Subkey: "Software\Classes\RotinaBordados.DST\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Tasks: assoc_dst

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\assets\rotinabordados.ico"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\assets\rotinabordados.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
