; Builds the Windows installer. Run from the folder that holds Nectar.sln:
;   dotnet publish .\Nectar.Application\Nectar.Application.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o .\publish\win-x64
;   ISCC.exe .\installer\Nectar.iss

; The version comes from the published app, which gets it from Directory.Build.props.
#define Major
#define Minor
#define Patch
#define Build
#expr GetVersionComponents(SourcePath + "..\publish\win-x64\Nectar.exe", Major, Minor, Patch, Build)

[Setup]
; Never change AppId: Windows uses it to recognize an existing installation, so the installer updates it in place.
; "Nectar" is the id the first installer got by default.
AppId=Nectar
AppName=Nectar
AppVersion={#Major}.{#Minor}.{#Patch}
DefaultDirName={autopf}\Nectar
DefaultGroupName=Nectar
UninstallDisplayIcon={app}\Nectar.exe
OutputDir=..\dist
OutputBaseFilename=Nectar-Setup-win-x64
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[InstallDelete]
; The first installer also shipped debug symbols; remove them when updating.
Type: files; Name: "{app}\*.pdb"

[Files]
Source: "..\publish\win-x64\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Nectar"; Filename: "{app}\Nectar.exe"
Name: "{autodesktop}\Nectar"; Filename: "{app}\Nectar.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Nectar.exe"; Description: "{cm:LaunchProgram,Nectar}"; Flags: nowait postinstall skipifsilent
