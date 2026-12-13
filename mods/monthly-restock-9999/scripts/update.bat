@echo off
chcp 65001 >nul
setlocal

set "ENV_FILE=%~dp0..\.env"
set "ENV_PUB_ID="
set "ENV_STEAMCMD="
set "ENV_VIS="

if exist "%ENV_FILE%" (
    for /f "usebackq tokens=1,* delims==" %%A in ("%ENV_FILE%") do (
        if /i "%%A"=="PUBLISHED_FILE_ID" set "ENV_PUB_ID=%%B"
        if /i "%%A"=="STEAMCMD_PATH"     set "ENV_STEAMCMD=%%B"
        if /i "%%A"=="VISIBILITY"        set "ENV_VIS=%%B"
    )
)

echo === Monthly Shop Restock 9999 - Update Existing Steam Workshop Item ===
echo (Reads non-sensitive defaults from .env; never creates a duplicate Workshop item.)
echo.

if not "%ENV_PUB_ID%"=="" (
    set /p "PUBLISHED_ID=Workshop ID [%ENV_PUB_ID%]: "
) else (
    set /p "PUBLISHED_ID=Workshop ID (leave blank to reuse workshop.vdf): "
)
if "%PUBLISHED_ID%"=="" set "PUBLISHED_ID=%ENV_PUB_ID%"

set /p "STEAM_USER=Steam username: "
if "%STEAM_USER%"=="" (
    echo Error: Steam username is required.
    pause
    exit /b 1
)

if not "%ENV_STEAMCMD%"=="" (
    set /p "STEAMCMD_PATH=steamcmd.exe path [%ENV_STEAMCMD%]: "
) else (
    set /p "STEAMCMD_PATH=steamcmd.exe path (leave blank to auto-detect): "
)
if "%STEAMCMD_PATH%"=="" set "STEAMCMD_PATH=%ENV_STEAMCMD%"

set /p "CHANGE_NOTE=Change note (e.g. v1.0.1 bugfix): "
if "%CHANGE_NOTE%"=="" set "CHANGE_NOTE=Update"

if not "%ENV_VIS%"=="" (
    set /p "VISIBILITY=Visibility (0=Public, 1=Friends, 2=Hidden) [%ENV_VIS%]: "
) else (
    set /p "VISIBILITY=Visibility (0=Public, 1=Friends, 2=Hidden, leave blank to keep current): "
)
if "%VISIBILITY%"=="" set "VISIBILITY=%ENV_VIS%"

set /p "DRY_RUN=Dry run only? (y/N) [N]: "

if not "%STEAMCMD_PATH%"=="" set "STEAMCMD_PATH=%STEAMCMD_PATH:"=%"

set "PS_ARGS=-SteamUser "%STEAM_USER%" -ChangeNote "%CHANGE_NOTE%""
if not "%PUBLISHED_ID%"=="" set "PS_ARGS=%PS_ARGS% -PublishedFileId "%PUBLISHED_ID%""
if not "%STEAMCMD_PATH%"=="" set "PS_ARGS=%PS_ARGS% -SteamCmdPath "%STEAMCMD_PATH%""
if not "%VISIBILITY%"=="" set "PS_ARGS=%PS_ARGS% -Visibility %VISIBILITY%"
if /i "%DRY_RUN%"=="y" set "PS_ARGS=%PS_ARGS% -DryRun"

echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0update.ps1" %PS_ARGS%
echo.
pause
