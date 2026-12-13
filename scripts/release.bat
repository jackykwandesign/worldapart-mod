@echo off
chcp 65001 >nul
setlocal

echo === Monthly Shop Restock 9999 - Steam Workshop Release ===
echo.

set /p STEAM_USER=Steam username: 
if "%STEAM_USER%"=="" (
    echo Error: Steam username is required.
    pause
    exit /b 1
)

set /p STEAMCMD_PATH=steamcmd.exe path (leave blank to auto-detect): 
set /p CHANGE_NOTE=Change note [Release v1.0.0]: 
if "%CHANGE_NOTE%"=="" set CHANGE_NOTE=Release v1.0.0

set /p VISIBILITY=Visibility (0=Public, 1=Friends, 2=Hidden) [2]: 
if "%VISIBILITY%"=="" set VISIBILITY=2

set /p PREVIEW_FILE=Preview image path (leave blank to auto-detect preview.jpg/png): 
set /p DRY_RUN=Dry run only? (y/N) [N]: 

if not "%STEAMCMD_PATH%"=="" set "STEAMCMD_PATH=%STEAMCMD_PATH:"=%"
if not "%PREVIEW_FILE%"=="" set "PREVIEW_FILE=%PREVIEW_FILE:"=%"

set "PS_ARGS=-SteamUser "%STEAM_USER%" -ChangeNote "%CHANGE_NOTE%" -Visibility %VISIBILITY%"
if not "%STEAMCMD_PATH%"=="" set "PS_ARGS=%PS_ARGS% -SteamCmdPath "%STEAMCMD_PATH%""
if not "%PREVIEW_FILE%"=="" set "PS_ARGS=%PS_ARGS% -PreviewFile "%PREVIEW_FILE%""
if /i "%DRY_RUN%"=="y" set "PS_ARGS=%PS_ARGS% -DryRun"

echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0release.ps1" %PS_ARGS%
echo.
pause
