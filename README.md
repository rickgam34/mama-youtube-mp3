# Mama YouTube MP3

Programa de escritorio para Windows que ES YouTube por dentro (WebView2)
y descarga en MP3 la canción que se está viendo, con un botón inyectado
junto a "Me gusta / Compartir", con el estilo de los botones de YouTube.

Hecho para una persona que casi no sabe usar la computadora: una sola
ventana, YouTube tal cual, un botón de descarga y una franja de estado
con letras grandes. Sin menús, sin enlaces, sin opciones raras.

El programa se actualiza solo desde GitHub Releases (como Chuletitas):
al arrancar consulta el último Release y ofrece instalarlo con un botón
grande. El zip de actualización puede traer también un `yt-dlp.exe`
nuevo (YouTube cambia y yt-dlp se rompe de vez en cuando).

## Requisitos para compilar

- SDK de .NET 8 (`dotnet --version` → 8.x).
- Se compila para Windows desde Linux con `EnableWindowsTargeting`.

## Ponerlo en GitHub (5 pasos)

1. **Crear el repo:** en GitHub, crea un repo nuevo llamado
   `mama-youtube-mp3` (dueño `rickgam34`). Tiene que ser **PÚBLICO**:
   si es privado, la actualización automática no funciona (la app
   consulta la API de GitHub sin login).
2. **Subir el código:**
   ```sh
   git init
   git add .
   git commit -m "v1.0.1"
   git branch -M main
   git remote add origin https://github.com/rickgam34/mama-youtube-mp3.git
   git push -u origin main
   ```
3. **Compilar** como se explica arriba (el exe queda en `./publicar/`).
4. **Crear la Release v1.0.1:** en GitHub → Releases → "Draft a new
   release", tag `v1.0.1`, título `v1.0.1`, sube el archivo
   `MamaYouTubeMP3-actualizacion.zip` (exe + yt-dlp.exe) como asset
   y publica la release. A partir de ahí, el programa ofrecerá
   actualizarse solo.
5. **Versiones nuevas después:** sube `VersionActual` en `Config.cs`,
   recompila, arma el zip nuevo y crea un Release con el tag nuevo
   (`v1.1.0`, `v1.2.0`...). El zip puede llevar un `yt-dlp.exe`
   nuevo cuando YouTube rompa el viejo.

## Cómo compilar

```sh
dotnet restore
dotnet publish -c Release -r win-x64 --self-contained \
  -p:EnableWindowsTargeting=true -p:PublishSingleFile=true \
  -o ./publicar
```

El exe queda en `./publicar/MamaYoutubeMp3.exe` (un solo archivo).
Junto a él tienen que ir `yt-dlp.exe` y `ffmpeg.exe` (ver abajo).

## Dónde se cambian el repo y la versión

Todo está en UN SOLO lugar: `Config.cs`.

- `DuenoGitHub` / `RepoGitHub`: dueño y nombre del repo (por defecto
  `rickgam34` / `mama-youtube-mp3`).
- `VersionActual`: versión de esta copia (va en `1.0.1`).
  Se sube en cada release.
- `NombreAssetActualizacion`: `MamaYouTubeMP3-actualizacion.zip`.

## Cómo publicar una versión nueva

1. Sube `VersionActual` en `Config.cs` (p. ej. `1.0.1` → `1.1.0`).
2. Compila como arriba.
3. Arma el zip de actualización con el exe nuevo (y el `yt-dlp.exe`
   nuevo si hay uno):
   ```sh
   cd publicar
   zip ../MamaYouTubeMP3-actualizacion.zip MamaYoutubeMp3.exe yt-dlp.exe
   ```
   El zip también puede llevar `ffmpeg.exe` si alguna vez cambia.
4. En GitHub, crea un Release con el tag `vX.Y.Z` (p. ej. `v1.1.0`)
   y sube `MamaYouTubeMP3-actualizacion.zip` como asset.
5. Al abrir el programa, saldrá el aviso "¿La instalo?" y al aceptar
   se descarga el zip, se instala solo y el programa se vuelve a abrir.

IMPORTANTE: el repo tiene que ser PÚBLICO para que la actualización
automática funcione (la app consulta la API de GitHub sin login).
El tag siempre con el formato `vX.Y.Z`.

## Cómo se consiguió yt-dlp.exe y ffmpeg.exe

- `yt-dlp.exe`: https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe
- `ffmpeg.exe`: build de Windows de https://www.gyan.dev/ffmpeg/builds/
  (paquete "essentials", se saca `bin/ffmpeg.exe` del zip).

## Estructura

- `Program.cs` — arranque de WinForms.
- `Form1.cs` — ventana única: WebView2 + botón inyectado en YouTube
  + franja de estado + píldora flotante de respaldo + descarga con yt-dlp.
- `Config.cs` — repo de GitHub y versión actual.
- `Actualizador.cs` — chequeo de versión en GitHub y auto-instalación.
- `app.ico` — icono de la app (rojo YouTube + play + flecha de
  descarga), en 256/48/32/16. El exe lo lleva incrustado
  (`<ApplicationIcon>` en el .csproj) y el instalador lo usa
  para los accesos directos.

## Instalador (.msi con WiX y .exe con Inno Setup)

La mamá no tiene que descomprimir ningún zip: doble clic en el
instalador, Siguiente, Siguiente, y queda el icono "YouTube MP3"
en el escritorio y en el Menú Inicio. Instalación POR USUARIO
(sin contraseña de administrador) en `%LocalAppData%\MamaYouTubeMP3`.

- `MamaYouTubeMP3.wxs` — proyecto WiX v4 para el .msi
  (salida: `MamaYouTubeMP3-Setup-1.0.1.msi`).
- `build-msi.bat` — compila el .msi (doble clic, EN WINDOWS).
- `MamaYouTubeMP3.iss` — proyecto de Inno Setup 6, alternativa
  al .msi: abrirlo en Inno Setup Compiler y pulsar Compilar.
  Sale `MamaYouTubeMP3-Setup-1.0.1.exe` (instalador .exe).
- **UpgradeCode / AppId FIJO: `{36DF1B20-1D2D-441B-AF44-D0C143EDEE0D}`**
  (el mismo GUID en el .wxs y en el .iss). NO CAMBIARLO NUNCA:
  es lo que hace que una versión nueva actualice la instalada
  en vez de instalar en paralelo.

Compilar el .msi en Windows (con .NET SDK instalado):
```bat
dotnet tool install --global wix --version 4.0.6
wix extension add WixToolset.UI.wixext
wix build MamaYouTubeMP3.wxs -ext WixToolset.UI.wixext -culture es-ES -o ..\MamaYouTubeMP3-Setup-1.0.1.msi
```

OJO: en Linux NO se puede compilar el .msi. WiX rechaza
`Directory/@Name` con el error WIX0389 y su generador de
gabinetes es un ejecutable Win32; los mantenedores de WiX lo
confirman como por diseño (wixtoolset/issues 7154). Probado
con WiX 7.0.1 y 4.0.6 en Linux: mismo error en las dos.
Por eso el .msi no viene precompilado: se compila en Windows
con `build-msi.bat`, o se usa el instalador de Inno Setup
(`MamaYouTubeMP3.iss`), que es más simple de compilar.

Versión nueva del instalador: cambiar SOLO `Version="1.0.1"`
en el .wxs (y `AppVersion` en el .iss, y `VersionActual` en
`Config.cs`), recompilar y publicar la Release en GitHub
como siempre. El UpgradeCode/AppId NO se toca.
