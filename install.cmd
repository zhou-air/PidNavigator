@echo off
rem Double-click entry: build then install P&ID Navigator into AutoCAD (current user).
rem Keep this file pure ASCII - non-ASCII in .cmd/.bat gets mangled by code pages.
setlocal
cd /d "%~dp0"
echo === P&ID Navigator : build + install ===
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\build.ps1"
if errorlevel 1 goto fail
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\install-autocad.ps1"
if errorlevel 1 goto fail
echo.
echo Done. Open AutoCAD and type PIDNAV in the command line.
echo NOTE: AutoCAD only scans the plugin folder when it STARTS. If AutoCAD was
echo       already running before this install, close it completely and start it
echo       again - otherwise PIDNAV will not be recognized.
pause
exit /b 0
:fail
echo.
echo FAILED. See messages above.
pause
exit /b 1
