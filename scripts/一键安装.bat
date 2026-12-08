@echo off
chcp 65001 >nul
setlocal

set "BASE_DIR=%~dp0"
set "DLL_PATH=%BASE_DIR%my_thumbs.dll"
set "APP_PATH=%BASE_DIR%MyThumbsApp.exe"
set "CLSID={8A4F9C21-6B3D-4E1A-9F82-123456789ABC}"
set "THUMB_EXT={e357fccd-a995-4576-b01f-234630154e96}"

if not exist "%DLL_PATH%" (
    echo [错误] 找不到 my_thumbs.dll！请确保已完整解压压缩包后再运行。
    pause
    exit /b 1
)
if not exist "%APP_PATH%" (
    echo [错误] 找不到 MyThumbsApp.exe！请确保已完整解压压缩包后再运行。
    pause
    exit /b 1
)

echo ========================================================
echo   正在安装 MyThumbs 2K 全功能版
echo   (缩略图扩展 + 空格快速预览 + 右键工具箱 + 贴图 + OCR)
echo ========================================================
echo.

:: 1. 停止旧的后台进程
taskkill /f /im MyThumbsApp.exe >nul 2>&1

:: 2. 注册资源管理器缩略图 COM 组件
reg add "HKCU\Software\Classes\CLSID\%CLSID%" /ve /d "MyThumbs Shell Extension" /f >nul
reg add "HKCU\Software\Classes\CLSID\%CLSID%\InprocServer32" /ve /d "%DLL_PATH%" /f >nul
reg add "HKCU\Software\Classes\CLSID\%CLSID%\InprocServer32" /v "ThreadingModel" /d "Apartment" /f >nul

for %%E in (.psd .tga .exr .hdr .dds .qoi .webp .tif .tiff .pnm .ppm .pgm .pbm .ff) do (
    reg add "HKCU\Software\Classes\%%E\ShellEx\%THUMB_EXT%" /ve /d "%CLSID%" /f >nul
)
echo [1/4] 资源管理器缩略图扩展已注册。

:: 3. 注册右键级联工具箱菜单 (不占满右键菜单)
set "MENU_KEY=HKCU\Software\Classes\*\shell\MyThumbsToolkit"
reg delete "%MENU_KEY%" /f >nul 2>&1
reg add "%MENU_KEY%" /v "MUIVerb" /d "MyThumbs 图像工具箱" /f >nul
reg add "%MENU_KEY%" /v "SubCommands" /d "" /f >nul

reg add "%MENU_KEY%\shell\01_preview" /ve /d "快速预览" /f >nul
reg add "%MENU_KEY%\shell\01_preview\command" /ve /d ""%APP_PATH%" preview "%%1"" /f >nul

reg add "%MENU_KEY%\shell\02_topng" /ve /d "转换为 PNG" /f >nul
reg add "%MENU_KEY%\shell\02_topng\command" /ve /d ""%APP_PATH%" convert png "%%1"" /f >nul

reg add "%MENU_KEY%\shell\03_tojpg" /ve /d "转换为 JPG" /f >nul
reg add "%MENU_KEY%\shell\03_tojpg\command" /ve /d ""%APP_PATH%" convert jpg "%%1"" /f >nul

reg add "%MENU_KEY%\shell\04_towebp" /ve /d "转换为 WebP" /f >nul
reg add "%MENU_KEY%\shell\04_towebp\command" /ve /d ""%APP_PATH%" convert webp "%%1"" /f >nul

reg add "%MENU_KEY%\shell\05_rotate" /ve /d "顺时针旋转 90°" /f >nul
reg add "%MENU_KEY%\shell\05_rotate\command" /ve /d ""%APP_PATH%" rotate 90 "%%1"" /f >nul

reg add "%MENU_KEY%\shell\06_resize50" /ve /d "缩放为 50%% 尺寸" /f >nul
reg add "%MENU_KEY%\shell\06_resize50\command" /ve /d ""%APP_PATH%" resize 50 "%%1"" /f >nul

reg add "%MENU_KEY%\shell\07_ocr" /ve /d "OCR 提取图片文字" /f >nul
reg add "%MENU_KEY%\shell\07_ocr\command" /ve /d ""%APP_PATH%" ocr "%%1"" /f >nul

reg add "%MENU_KEY%\shell\08_pin" /ve /d "置顶贴图到屏幕" /f >nul
reg add "%MENU_KEY%\shell\08_pin\command" /ve /d ""%APP_PATH%" pin "%%1"" /f >nul

reg add "%MENU_KEY%\shell\09_wallpaper" /ve /d "设为桌面壁纸" /f >nul
reg add "%MENU_KEY%\shell\09_wallpaper\command" /ve /d ""%APP_PATH%" wallpaper "%%1"" /f >nul
echo [2/4] 右键图像工具箱菜单已注册。

:: 4. 添加开机自启（保证空格键快速预览和快捷键贴图随时可用）
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "MyThumbs2K" /d ""%APP_PATH%"" /f >nul
echo [3/4] 已设置开机自动启动后台服务（托盘图标）。

:: 5. 重启资源管理器并启动后台服务
echo [4/4] 正在重启资源管理器并启动空格预览服务...
taskkill /f /im explorer.exe >nul 2>&1
timeout /t 2 /nobreak >nul
start explorer.exe
timeout /t 1 /nobreak >nul
start "" "%APP_PATH%"

echo.
echo ========================================================
echo   安装完成！全部功能已免费启用：
echo   1. 文件夹直接显示 PSD / TGA / EXR / WebP 等缩略图
echo   2. 选中任意图片按【空格键】瞬间快速预览 (200+格式)
echo   3. 按【Alt + Shift + P】一键把剪贴板截图置顶贴在屏幕上
echo   4. 右键图片 -> MyThumbs 图像工具箱 (转格式/缩放/OCR/贴图)
echo   * 提示：请勿删除或移动当前文件夹里的文件。
echo ========================================================
pause
