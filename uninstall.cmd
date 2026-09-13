@echo off
rem Double-click entry: remove P&ID Navigator from AutoCAD (current user).
setlocal
echo === P&ID Navigator : uninstall ===
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\uninstall-autocad.ps1"
echo.
pause
exit /b 0
