@echo off
chcp 65001 >nul
setlocal

set "CLSID={8A4F9C21-6B3D-4E1A-9F82-123456789ABC}"
set "THUMB_EXT={e357fccd-a995-4576-b01f-234630154e96}"

echo ========================================================
echo   正在卸载 MyThumbs 2K 全功能版
echo ========================================================

taskkill /f /im MyThumbsApp.exe >nul 2>&1

reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "MyThumbs2K" /f >nul 2>&1
reg delete "HKCU\Software\Classes\*\shell\MyThumbsToolkit" /f >nul 2>&1
reg delete "HKCU\Software\Classes\CLSID\%CLSID%" /f >nul 2>&1

for %%E in (.psd .tga .exr .hdr .dds .qoi .webp .tif .tiff .pnm .ppm .pgm .pbm .ff) do (
    reg delete "HKCU\Software\Classes\%%E\ShellEx\%THUMB_EXT%" /f >nul 2>&1
)

powershell -NoProfile -ExecutionPolicy Bypass -Command "Remove-Item (Join-Path ([Environment]::GetFolderPath('Desktop')) 'MyThumbs 2K.lnk') -ErrorAction SilentlyContinue; Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) 'MyThumbs 2K.lnk') -ErrorAction SilentlyContinue;"

echo 正在重启资源管理器以释放文件占用...
taskkill /f /im explorer.exe >nul 2>&1
timeout /t 2 /nobreak >nul
start explorer.exe

echo.
echo 卸载完成！现在你可以安全删除整个文件夹。
pause
