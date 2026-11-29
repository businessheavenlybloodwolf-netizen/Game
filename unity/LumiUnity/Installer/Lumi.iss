; Windows-Installer für LUMI (Unity-Fassung) – Inno Setup 6.
; Gebaut von Release-LumiUnity.ps1:  ISCC.exe /DAppVersion=1.0.0 Lumi.iss
; Ausgabe: Installer\Output\LUMI-und-das-Morgenlicht-Setup-<v>.exe (+ …-1.bin … bei mehr als 2 GB; GitHub erlaubt max. 2 GB je Datei)
; Das Spiel aktualisiert sich selbst (LumiUpdater): lädt diese Dateien und startet den Installer mit /SILENT.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#define BuildDir "..\Build\Windows"
#define ExeName "LUMI und das Morgenlicht.exe"

[Setup]
AppId={{C6D359BC-9A35-498F-9BA1-AECF307E7160}
AppName=LUMI und das Morgenlicht
AppVersion={#AppVersion}
AppVerName=LUMI und das Morgenlicht {#AppVersion}
AppPublisher=Lumi
AppPublisherURL=https://github.com/businessheavenlybloodwolf-netizen/Game
AppUpdatesURL=https://github.com/businessheavenlybloodwolf-netizen/Game/releases
DefaultDirName={autopf}\LUMI und das Morgenlicht
DefaultGroupName=LUMI und das Morgenlicht
DisableProgramGroupPage=yes
; Wahl beim ersten Start: für alle Benutzer (Admin) oder nur für mich – Updates nutzen danach denselben Ordner
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UsePreviousAppDir=yes
UsePreviousPrivileges=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
SetupIconFile=..\..\..\assets\icon.ico
UninstallDisplayIcon={app}\{#ExeName}
OutputDir=Output
OutputBaseFilename=LUMI-und-das-Morgenlicht-Setup-{#AppVersion}
Compression=lzma2/normal
SolidCompression=yes
LZMAUseSeparateProcess=yes
LZMANumBlockThreads=8
DiskSpanning=yes
DiskSliceSize=1900000000
SlicesPerDisk=1
; laufendes Spiel beim Update schließen und danach neu starten
CloseApplications=force
RestartApplications=no
WizardStyle=modern
ShowLanguageDialog=auto

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[InstallDelete]
; alte Spieldaten vor dem Update entfernen (Spielstände liegen in AppData und bleiben erhalten)
Type: filesandordirs; Name: "{app}\Lumi_Data"
Type: files; Name: "{app}\Lumi.exe"
Type: filesandordirs; Name: "{app}\LUMI und das Morgenlicht_Data"

[Files]
Source: "{#BuildDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*_BurstDebugInformation_DoNotShip,*_BackUpThisFolder_ButDontShipItWithYourGame"

[Icons]
Name: "{group}\LUMI und das Morgenlicht"; Filename: "{app}\{#ExeName}"
Name: "{group}\LUMI und das Morgenlicht (Vulkan)"; Filename: "{app}\{#ExeName}"; Parameters: "-force-vulkan"
Name: "{group}\{cm:UninstallProgram,LUMI und das Morgenlicht}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\LUMI und das Morgenlicht"; Filename: "{app}\{#ExeName}"; Tasks: desktopicon

[Run]
; nach der Installation (auch beim stillen Update) das Spiel starten
Filename: "{app}\{#ExeName}"; Description: "{cm:LaunchProgram,LUMI und das Morgenlicht}"; Flags: nowait postinstall
