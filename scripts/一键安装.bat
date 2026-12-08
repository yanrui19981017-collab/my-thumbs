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
echo   正在安装 MyThumbs 2K 全功能版 (含设置中心 + 空格预览)
echo ========================================================
echo.

taskkill /f /im MyThumbsApp.exe >nul 2>&1

:: 1. 注册资源管理器缩略图 COM 组件
reg add "HKCU\Software\Classes\CLSID\%CLSID%" /ve /d "MyThumbs Shell Extension" /f >nul
reg add "HKCU\Software\Classes\CLSID\%CLSID%\InprocServer32" /ve /d "%DLL_PATH%" /f >nul
reg add "HKCU\Software\Classes\CLSID\%CLSID%\InprocServer32" /v "ThreadingModel" /d "Apartment" /f >nul

for %%E in (.psd .tga .exr .hdr .dds .qoi .webp .tif .tiff .pnm .ppm .pgm .pbm .ff) do (
    reg add "HKCU\Software\Classes\%%E\ShellEx\%THUMB_EXT%" /ve /d "%CLSID%" /f >nul
)
echo [1/5] 资源管理器缩略图扩展已注册。

:: 2. 注册右键图像工具箱菜单
set "MENU_KEY=HKCU\Software\Classes\*\shell\MyThumbsToolkit"
reg delete "%MENU_KEY%" /f >nul 2>&1
reg add "%MENU_KEY%" /v "MUIVerb" /d "MyThumbs 图像工具箱" /f >nul
reg add "%MENU_KEY%" /v "SubCommands" /d "" /f >nul
reg add "%MENU_KEY%" /v "Icon" /d "\"%APP_PATH%\",0" /f >nul

reg add "%MENU_KEY%\shell\01_preview" /ve /d "快速预览" /f >nul
reg add "%MENU_KEY%\shell\01_preview\command" /ve /d "\"%APP_PATH%\" preview \"%%1\"" /f >nul

reg add "%MENU_KEY%\shell\02_topng" /ve /d "转换为 PNG" /f >nul
reg add "%MENU_KEY%\shell\02_topng\command" /ve /d "\"%APP_PATH%\" convert png \"%%1\"" /f >nul

reg add "%MENU_KEY%\shell\03_tojpg" /ve /d "转换为 JPG" /f >nul
reg add "%MENU_KEY%\shell\03_tojpg\command" /ve /d "\"%APP_PATH%\" convert jpg \"%%1\"" /f >nul

reg add "%MENU_KEY%\shell\04_towebp" /ve /d "转换为 WebP" /f >nul
reg add "%MENU_KEY%\shell\04_towebp\command" /ve /d "\"%APP_PATH%\" convert webp \"%%1\"" /f >nul

reg add "%MENU_KEY%\shell\05_rotate" /ve /d "顺时针旋转 90°" /f >nul
reg add "%MENU_KEY%\shell\05_rotate\command" /ve /d "\"%APP_PATH%\" rotate 90 \"%%1\"" /f >nul

reg add "%MENU_KEY%\shell\06_resize50" /ve /d "缩放为 50%% 尺寸" /f >nul
reg add "%MENU_KEY%\shell\06_resize50\command" /ve /d "\"%APP_PATH%\" resize 50 \"%%1\"" /f >nul

reg add "%MENU_KEY%\shell\07_ocr" /ve /d "OCR 提取图片文字" /f >nul
reg add "%MENU_KEY%\shell\07_ocr\command" /ve /d "\"%APP_PATH%\" ocr \"%%1\"" /f >nul

reg add "%MENU_KEY%\shell\08_pin" /ve /d "置顶贴图到屏幕" /f >nul
reg add "%MENU_KEY%\shell\08_pin\command" /ve /d "\"%APP_PATH%\" pin \"%%1\"" /f >nul

reg add "%MENU_KEY%\shell\09_wallpaper" /ve /d "设为桌面壁纸" /f >nul
reg add "%MENU_KEY%\shell\09_wallpaper\command" /ve /d "\"%APP_PATH%\" wallpaper \"%%1\"" /f >nul
echo [2/5] 右键图像工具箱菜单已注册。

:: 3. 添加开机静默自启
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "MyThumbs2K" /d "\"%APP_PATH%\" --silent" /f >nul
echo [3/5] 已设置开机自动启动后台服务。

:: 4. 在桌面和开始菜单创建快捷方式（方便随时搜到和打开设置中心）
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ws = New-Object -ComObject WScript.Shell; $d = [Environment]::GetFolderPath('Desktop'); $s = Join-Path $d 'MyThumbs 2K.lnk'; $sc = $ws.CreateShortcut($s); $sc.TargetPath = '%APP_PATH%'; $sc.WorkingDirectory = '%BASE_DIR%'; $sc.Save(); $sm = Join-Path ([Environment]::GetFolderPath('Programs')) 'MyThumbs 2K.lnk'; $sc2 = $ws.CreateShortcut($sm); $sc2.TargetPath = '%APP_PATH%'; $sc2.WorkingDirectory = '%BASE_DIR%'; $sc2.Save();"
echo [4/5] 已在桌面和开始菜单创建「MyThumbs 2K」快捷方式。

:: 5. 重启资源管理器并打开设置中心
echo [5/5] 正在重启资源管理器并启动 MyThumbs 2K...
taskkill /f /im explorer.exe >nul 2>&1
timeout /t 2 /nobreak >nul
start explorer.exe
timeout /t 1 /nobreak >nul
start "" "%APP_PATH%"

echo.
echo ========================================================
echo   安装完成！设置中心窗口即将自动弹出。
echo   以后随时可以：
echo   1. 双击桌面「MyThumbs 2K」或在开始菜单搜索打开设置中心
echo   2. 在文件夹或桌面选中图片，按【空格键】瞬间快速预览
echo   3. 在预览窗口用【← / →】切换上一张/下一张图片
echo ========================================================
pause
