@echo off
REM Compila el instalador MSI de YouTube MP3 para Mamá (WiX v4, EN WINDOWS)
REM Requisito: .NET SDK instalado (https://dotnet.microsoft.com/download)
REM En Linux NO funciona: WiX rechaza Directory/@Name (WIX0389) por diseño.
dotnet tool install --global wix --version 4.0.6
wix extension add WixToolset.UI.wixext
cd /d %~dp0
wix build MamaYouTubeMP3.wxs -ext WixToolset.UI.wixext -culture es-ES -o ..\MamaYouTubeMP3-Setup-1.0.1.msi
echo.
echo Si no hubo errores, el instalador quedo en ..\MamaYouTubeMP3-Setup-1.0.1.msi
pause
