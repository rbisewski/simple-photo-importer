; Inno Setup 6 script for Simple Photo Importer.
; Build:  iscc /DArch=x64 /DAppVersion=1.0.0 installer\PhotoImporter.iss
; Expects the self-contained publish output in artifacts\publish\win-<Arch> (see build.ps1).

#ifndef Arch
  #define Arch "x64"
#endif
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#define AppName "Simple Photo Importer"
#define AppExe "PhotoImporter.exe"
#define SourceDir "..\artifacts\publish\win-" + Arch

; COM class of the AutoPlay IHWEventHandler. Must match AutoPlayServer.Clsid.
; Leading "{{" is Inno's escape for a literal "{".
#define Clsid "{{04156DFA-9D17-4809-8914-11FD8DE84408}"
#define ProgId "SimplePhotoImporter.AutoPlay"
#define Handler "SimplePhotoImporterImportOnArrival"
#define AutoPlay "Software\Microsoft\Windows\CurrentVersion\Explorer\AutoplayHandlers"

; WPD content types (WPD_CONTENT_TYPE_IMAGE / _VIDEO) a phone advertises as a "source".
#define WpdImageSource "{{EF2107D5-A52A-4243-A26B-62D4176D7603}"
#define WpdVideoSource "{{9261B03C-3D78-4519-85E3-02C5E1F50BB9}"

[Setup]
AppId={{9C3B5E7A-2F41-4D8B-A6E0-7B1C2D3E4F50}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppName}
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
OutputDir=..\artifacts\installer
OutputBaseFilename=SimplePhotoImporter-Setup-{#AppVersion}-{#Arch}
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
MinVersion=10.0.17763
; AutoPlay handlers and the COM server are registered machine-wide.
PrivilegesRequired=admin
SetupIconFile=..\src\PhotoImporter.App\Assets\AppIcon.ico
UninstallDisplayIcon={app}\{#AppExe}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"

[Registry]
; Out-of-process COM server: COM starts "PhotoImporter.exe -Embedding" when AutoPlay asks for the handler.
Root: HKLM; Subkey: "Software\Classes\CLSID\{#Clsid}"; ValueType: string; ValueData: "{#AppName} AutoPlay handler"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\Classes\CLSID\{#Clsid}\LocalServer32"; ValueType: string; ValueData: """{app}\{#AppExe}"""
Root: HKLM; Subkey: "Software\Classes\CLSID\{#Clsid}\ProgID"; ValueType: string; ValueData: "{#ProgId}"
Root: HKLM; Subkey: "Software\Classes\{#ProgId}"; ValueType: string; ValueData: "{#AppName} AutoPlay handler"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\Classes\{#ProgId}\CLSID"; ValueType: string; ValueData: "{#Clsid}"

; AutoPlay handler: shown as "Import photos and videos (Simple Photo Importer)".
Root: HKLM; Subkey: "{#AutoPlay}\Handlers\{#Handler}"; Flags: uninsdeletekey
Root: HKLM; Subkey: "{#AutoPlay}\Handlers\{#Handler}"; ValueType: string; ValueName: "Action"; ValueData: "Import photos and videos"
Root: HKLM; Subkey: "{#AutoPlay}\Handlers\{#Handler}"; ValueType: string; ValueName: "Provider"; ValueData: "{#AppName}"
Root: HKLM; Subkey: "{#AutoPlay}\Handlers\{#Handler}"; ValueType: expandsz; ValueName: "DefaultIcon"; ValueData: "{app}\{#AppExe},0"
Root: HKLM; Subkey: "{#AutoPlay}\Handlers\{#Handler}"; ValueType: string; ValueName: "ProgID"; ValueData: "{#ProgId}"
Root: HKLM; Subkey: "{#AutoPlay}\Handlers\{#Handler}"; ValueType: string; ValueName: "InitCmdLine"; ValueData: "/autoplay"

; Offer the handler when a phone/camera (MTP or PTP) that holds pictures or videos is connected.
Root: HKLM; Subkey: "{#AutoPlay}\EventHandlers\WPD\Source\{#WpdImageSource}"; ValueType: string; ValueName: "{#Handler}"; ValueData: ""; Flags: uninsdeletevalue
Root: HKLM; Subkey: "{#AutoPlay}\EventHandlers\WPD\Source\{#WpdVideoSource}"; ValueType: string; ValueName: "{#Handler}"; ValueData: ""; Flags: uninsdeletevalue

[Run]
Filename: "ms-settings:autoplay"; Description: "Open AutoPlay settings to make {#AppName} the default for phones"; Flags: postinstall shellexec skipifsilent unchecked
