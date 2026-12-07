; ============================================================
; Instalador de YouTube MP3 para Mamá (Inno Setup 6)
; ------------------------------------------------------------
; COMPILAR EN WINDOWS: instalar Inno Setup 6 (gratis,
; jrsoftware.org), abrir este archivo y pulsar Compilar.
; Sale el instalador MamaYouTubeMP3-Setup-1.0.1.exe
; en la carpeta de arriba (la del programa).
;
; AppId FIJO: {36DF1B20-1D2D-441B-AF44-D0C143EDEE0D}
; (el mismo GUID que el UpgradeCode del .msi de WiX).
; NO CAMBIARLO NUNCA: es lo que hace que una versión nueva
; actualice la instalada en vez de instalar en paralelo.
; Al sacar una versión nueva, cambiar SOLO AppVersion
; (y la versión en Config.cs) y recompilar.
;
; Instalación POR USUARIO (PrivilegesRequired=lowest):
; no pide contraseña de administrador. Destino:
; %LocalAppData%\MamaYouTubeMP3. Iconos en Escritorio
; y Menú Inicio, "YouTube MP3". Asistente en español.
; ============================================================

[Setup]
AppName=YouTube MP3 para Mamá
AppVersion=1.0.1
AppId={{36DF1B20-1D2D-441B-AF44-D0C143EDEE0D}
AppPublisher=Rick
AppPublisherURL=https://github.com/rickgam34/mama-youtube-mp3
DefaultDirName={localappdata}\MamaYouTubeMP3
DefaultGroupName=YouTube MP3
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..
OutputBaseFilename=MamaYouTubeMP3-Setup-1.0.1
SetupIconFile=app.ico
UninstallDisplayIcon={app}\MamaYoutubeMp3.exe
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
DisableDirPage=yes
DisableProgramGroupPage=yes
Uninstallable=yes

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
Source: "..\MamaYoutubeMp3.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\yt-dlp.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\ffmpeg.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\WebView2Loader.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\D3DCompiler_47_cor3.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\PenImc_cor3.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\PresentationNative_cor3.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\vcruntime140_cor3.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\wpfgfx_cor3.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\runtimes\win-x64\native\WebView2Loader.dll"; DestDir: "{app}\runtimes\win-x64\native"; Flags: ignoreversion
Source: "..\README.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autodesktop}\YouTube MP3"; Filename: "{app}\MamaYoutubeMp3.exe"; IconFilename: "{app}\MamaYoutubeMp3.exe"
Name: "{autoprograms}\YouTube MP3\YouTube MP3"; Filename: "{app}\MamaYoutubeMp3.exe"; IconFilename: "{app}\MamaYoutubeMp3.exe"

[Run]
Filename: "{app}\MamaYoutubeMp3.exe"; Description: "Abrir YouTube MP3 ahora"; Flags: nowait postinstall skipifsilent
