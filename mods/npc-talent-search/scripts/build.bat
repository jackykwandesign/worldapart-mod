@echo off
chcp 65001 >nul
setlocal

echo === NPC Talent Search - Build DLL ===
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
echo.
pause
